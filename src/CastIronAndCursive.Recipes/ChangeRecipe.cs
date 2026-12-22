using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using CastIronAndCursive.Family;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CastIronAndCursive.Recipes;

internal sealed record RecipeChange(
    [property: Range(0, int.MaxValue)] int Version,
    [property: AllowedValues("save", "submit", "approve", "return", "archive")] string Action,
    string? Reason = null, string? Title = null, string? Author = null,
    string? Section = null, string? Ingredients = null, string? Directions = null,
    string? Yield = null, string? Temperature = null, string? Timing = null, string? Story = null);

internal static class ChangeRecipe
{
    internal static void Map(RouteGroupBuilder routes) =>
        routes.MapPut("/{id:guid}", HandleAsync)
            .WithName(nameof(ChangeRecipe))
            .WithSummary("Save or submit your recipe, or review a pending submission as an organizer.")
            .WithDescription("Use a new UUID and version 0 to create a recipe. For edits, send the latest version. " +
                "Omitted fields retain their current values. Returning a submission requires a reason.")
            .Accepts<RecipeChange>("application/json")
            .Produces<Recipe>()
            .Produces<RecipeError>(400)
            .Produces<RecipeError>(401)
            .Produces<RecipeError>(403)
            .Produces<RecipeError>(404)
            .Produces<RecipeError>(409)
            .Produces<RecipeError>(415);

    private static async Task<IResult> HandleAsync(
        Guid id, HttpContext context, ICurrentMember currentMember, DbContext db, CancellationToken token)
    {
        var member = await currentMember.GetAsync(context, token);
        if (member is null) return RecipeError.Result(401, "Sign in before saving a recipe.");
        if (!context.Request.HasJsonContentType()) return RecipeError.Result(415, "Send a JSON recipe.");

        RecipeChange? change;
        try
        {
            change = await context.Request.ReadFromJsonAsync<RecipeChange>(token);
        }
        catch (JsonException)
        {
            return RecipeError.Result(400, "Invalid recipe data.");
        }
        if (id == Guid.Empty || change is null || change.Version < 0)
            return RecipeError.Result(400, "Invalid recipe identifier or version.");

        var status = change.Action switch
        {
            "save" => "draft",
            "submit" => "pending",
            "approve" => "approved",
            "return" => "returned",
            "archive" => "archived",
            _ => null
        };
        if (status is null) return RecipeError.Result(400, "Choose a recipe action.");
        var reviewing = status is "approved" or "returned" or "archived";
        if (reviewing && !member.CanReview) return RecipeError.Result(403, "Only organizers can review recipes.");

        var (submitterId, previous) = await RecipeRows.LatestAsync(db, member.FamilyId, id, false, token);
        if (previous is null)
        {
            if (reviewing || change.Version != 0) return RecipeError.Result(404, "Recipe not found.");
            submitterId = member.Id;
        }
        else if (!reviewing && submitterId != member.Id)
        {
            return RecipeError.Result(403, "You can only edit your own recipes.");
        }

        if (change.Version != (previous?.Version ?? 0)) return Conflict();
        if (reviewing && previous?.Status != "pending") return RecipeError.Result(409, "This recipe is not awaiting review.");
        if (!reviewing && previous?.Status is "pending" or "archived")
            return RecipeError.Result(409, "This recipe cannot be edited in its current state.");

        var submitter = previous?.Submitter ?? member.Name;
        var reason = status is "returned" or "archived" ? change.Reason?.Trim() : null;
        if (status == "returned" && string.IsNullOrEmpty(reason))
            return RecipeError.Result(400, "Tell the contributor what needs to change.");

        var next = status is "returned" or "archived"
            ? previous! with { Version = change.Version + 1, Status = status, Reason = reason }
            : new Recipe(id, change.Version + 1, submitter, status, null,
                change.Title ?? previous?.Title ?? "",
                change.Author ?? previous?.Author ?? "",
                change.Section ?? previous?.Section ?? "",
                change.Ingredients ?? previous?.Ingredients ?? "",
                change.Directions ?? previous?.Directions ?? "",
                change.Yield ?? previous?.Yield ?? "",
                change.Temperature ?? previous?.Temperature ?? "",
                change.Timing ?? previous?.Timing ?? "",
                change.Story ?? previous?.Story ?? "");

        if (status is "pending" or "approved")
        {
            if (string.IsNullOrWhiteSpace(next.Title) || string.IsNullOrWhiteSpace(next.Ingredients)
                || string.IsNullOrWhiteSpace(next.Directions))
                return RecipeError.Result(400, "Include a title, ingredients and directions.");
            if (string.IsNullOrWhiteSpace(next.Author)) next = next with { Author = submitter };
            if (string.IsNullOrWhiteSpace(next.Section)) next = next with { Section = "Other" };
        }

        string[] details = [next.Title, next.Author, next.Section, next.Yield, next.Temperature, next.Timing];
        string[] content = [next.Ingredients, next.Directions, next.Story];
        if (details.Any(s => s.Length > 200) || content.Any(s => s.Length > 20_000) || reason?.Length > 1000)
            return RecipeError.Result(400, "A recipe field exceeds its length limit.");
        if (details.Concat(content).Append(reason ?? "").Any(s => s.Contains('\0')))
            return RecipeError.Result(400, "Remove invalid characters from the recipe.");

        return await AppendAsync(db, member, submitterId, next, token) ? Results.Ok(next) : Conflict();
    }

    private static IResult Conflict() => RecipeError.Result(409, "This recipe has changed. Reload to see the latest version.");

    private static async Task<bool> AppendAsync(
        DbContext db, Member member, Guid submitterId, Recipe recipe, CancellationToken token)
    {
        db.Add(new RecipeRevision
        {
            FamilyId = member.FamilyId,
            RecipeId = recipe.Id,
            Version = recipe.Version,
            SubmitterId = submitterId,
            ChangedBy = member.Id,
            Status = recipe.Status,
            Reason = recipe.Reason,
            Title = recipe.Title,
            Author = recipe.Author,
            Section = recipe.Section,
            Ingredients = recipe.Ingredients,
            Directions = recipe.Directions,
            Yield = recipe.Yield,
            Temperature = recipe.Temperature,
            Timing = recipe.Timing,
            Story = recipe.Story
        });
        try
        {
            await db.SaveChangesAsync(token);
            return true;
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "PK_recipe_revisions" })
        {
            return false;
        }
    }
}
