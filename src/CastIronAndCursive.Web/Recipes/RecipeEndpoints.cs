using System.Text.Json;
using Npgsql;
using NpgsqlTypes;

namespace CastIronAndCursive.Web;

public static class RecipeEndpoints
{
    private sealed record Recipe(Guid Id, int Version, string Submitter, string Status, string? Reason,
        string Title, string Author, string Section, string Ingredients, string Directions,
        string Yield, string Temperature, string Timing, string Story);

    private sealed record Change(int Version, string? Action, string? Reason, string? Title, string? Author,
        string? Section, string? Ingredients, string? Directions, string? Yield, string? Temperature,
        string? Timing, string? Story);

    public static void MapRecipes(this WebApplication app)
    {
        var recipes = app.MapGroup("/api/recipes");
        recipes.MapGet("/", ListAsync);
        recipes.MapGet("/{id:guid}", ReadAsync);
        recipes.MapPut("/{id:guid}", WriteAsync);
    }

    private static IResult Error(int status, string error) => Results.Json(new { error }, statusCode: status);

    private static Recipe ReadRecipe(NpgsqlDataReader row) => new(
        (Guid)row["recipe_id"], (int)row["version"], (string)row["submitter"], (string)row["status"],
        row["reason"] as string, (string)row["title"], (string)row["author"], (string)row["section"],
        (string)row["ingredients"], (string)row["directions"], (string)row["recipe_yield"],
        (string)row["temperature"], (string)row["timing"], (string)row["story"]);

    private static async Task<IResult> ListAsync(HttpContext context, NpgsqlDataSource db, CancellationToken token)
    {
        var member = await FamilyAccess.CurrentAsync(context, db, token);
        if (member is null) return Error(401, "Sign in to view the cookbook.");

        await using var command = db.CreateCommand("""
            WITH latest AS (
                SELECT DISTINCT ON (recipe_id) * FROM recipe_revisions
                WHERE family_id = @family
                ORDER BY recipe_id, version DESC
            ), published AS (
                SELECT DISTINCT ON (recipe_id) * FROM recipe_revisions
                WHERE family_id = @family AND status = 'approved'
                ORDER BY recipe_id, version DESC
            )
            SELECT r.*, m.name AS submitter FROM (
                SELECT *, true AS public_copy FROM published
                UNION ALL
                SELECT *, false AS public_copy FROM latest
                WHERE submitter_id = @member OR (@review AND status = 'pending')
            ) r
            JOIN members m ON m.family_id = r.family_id AND m.id = r.submitter_id
            ORDER BY r.changed_at, r.recipe_id
            """);
        command.Parameters.AddWithValue("family", member.FamilyId);
        command.Parameters.AddWithValue("member", member.Id);
        command.Parameters.AddWithValue("review", member.CanReview);

        var published = new List<Recipe>();
        var mine = new List<Recipe>();
        var pending = new List<Recipe>();
        await using var rows = await command.ExecuteReaderAsync(token);
        while (await rows.ReadAsync(token))
        {
            var recipe = ReadRecipe(rows);
            if ((bool)rows["public_copy"])
            {
                published.Add(recipe);
                continue;
            }
            if ((Guid)rows["submitter_id"] == member.Id) mine.Add(recipe);
            if (member.CanReview && recipe.Status == "pending") pending.Add(recipe);
        }
        return Results.Ok(new { published, mine, pending });
    }

    private static async Task<(Guid SubmitterId, Recipe? Recipe)> LatestAsync(
        NpgsqlDataSource db, Guid family, Guid id, bool approvedOnly, CancellationToken token)
    {
        await using var command = db.CreateCommand("""
            SELECT r.*, m.name AS submitter FROM recipe_revisions r
            JOIN members m ON m.family_id = r.family_id AND m.id = r.submitter_id
            WHERE r.family_id = @family AND r.recipe_id = @id AND (NOT @approvedOnly OR r.status = 'approved')
            ORDER BY r.version DESC LIMIT 1
            """);
        command.Parameters.AddWithValue("family", family);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("approvedOnly", approvedOnly);
        await using var row = await command.ExecuteReaderAsync(token);
        return await row.ReadAsync(token) ? ((Guid)row["submitter_id"], ReadRecipe(row)) : default;
    }

    private static async Task<IResult> ReadAsync(Guid id, HttpContext context, NpgsqlDataSource db, CancellationToken token)
    {
        var member = await FamilyAccess.CurrentAsync(context, db, token);
        if (member is null) return Error(401, "Sign in to view this recipe.");

        var (_, recipe) = await LatestAsync(db, member.FamilyId, id, true, token);
        return recipe is null ? Error(404, "Recipe not found.") : Results.Ok(recipe);
    }

    private static async Task<IResult> WriteAsync(Guid id, HttpContext context, NpgsqlDataSource db, CancellationToken token)
    {
        var member = await FamilyAccess.CurrentAsync(context, db, token);
        if (member is null) return Error(401, "Sign in before saving a recipe.");
        if (!context.Request.HasJsonContentType()) return Error(415, "Send a JSON recipe.");

        Change? change;
        try
        {
            change = await context.Request.ReadFromJsonAsync<Change>(token);
        }
        catch (JsonException)
        {
            return Error(400, "Invalid recipe data.");
        }
        if (id == Guid.Empty || change is null || change.Version < 0)
            return Error(400, "Invalid recipe identifier or version.");

        var status = change.Action switch
        {
            "save" => "draft",
            "submit" => "pending",
            "approve" => "approved",
            "return" => "returned",
            "archive" => "archived",
            _ => null
        };
        if (status is null) return Error(400, "Choose a recipe action.");
        var reviewing = status is "approved" or "returned" or "archived";
        if (reviewing && !member.CanReview) return Error(403, "Only organizers can review recipes.");

        var (submitterId, previous) = await LatestAsync(db, member.FamilyId, id, false, token);
        if (previous is null)
        {
            if (reviewing || change.Version != 0) return Error(404, "Recipe not found.");
            submitterId = member.Id;
        }
        else if (!reviewing && submitterId != member.Id)
        {
            return Error(403, "You can only edit your own recipes.");
        }

        if (change.Version != (previous?.Version ?? 0)) return Conflict();
        if (reviewing && previous?.Status != "pending") return Error(409, "This recipe is not awaiting review.");
        if (!reviewing && previous?.Status is "pending" or "archived")
            return Error(409, "This recipe cannot be edited in its current state.");

        var submitter = previous?.Submitter ?? member.Name;
        var reason = status is "returned" or "archived" ? change.Reason?.Trim() : null;
        if (status == "returned" && string.IsNullOrEmpty(reason))
            return Error(400, "Tell the contributor what needs to change.");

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
                return Error(400, "Include a title, ingredients and directions.");
            if (string.IsNullOrWhiteSpace(next.Author)) next = next with { Author = submitter };
            if (string.IsNullOrWhiteSpace(next.Section)) next = next with { Section = "Other" };
        }

        string[] details = [next.Title, next.Author, next.Section, next.Yield, next.Temperature, next.Timing];
        string[] content = [next.Ingredients, next.Directions, next.Story];
        if (details.Any(s => s.Length > 200) || content.Any(s => s.Length > 20_000) || reason?.Length > 1000)
            return Error(400, "A recipe field exceeds its length limit.");
        if (details.Concat(content).Append(reason ?? "").Any(s => s.Contains('\0')))
            return Error(400, "Remove invalid characters from the recipe.");

        return await AppendAsync(db, member, submitterId, next, token) ? Results.Ok(next) : Conflict();
    }

    private static IResult Conflict() => Error(409, "This recipe has changed. Reload to see the latest version.");

    private static async Task<bool> AppendAsync(
        NpgsqlDataSource db, Member member, Guid submitterId, Recipe recipe, CancellationToken token)
    {
        await using var command = db.CreateCommand("""
            INSERT INTO recipe_revisions (
                family_id, recipe_id, version, submitter_id, changed_by, status, reason,
                title, author, section, ingredients, directions, recipe_yield, temperature, timing, story)
            VALUES (
                @family, @id, @version, @submitter, @actor, @status, @reason,
                @title, @author, @section, @ingredients, @directions, @yield, @temperature, @timing, @story)
            ON CONFLICT (family_id, recipe_id, version) DO NOTHING
            """);
        command.Parameters.AddWithValue("family", member.FamilyId);
        command.Parameters.AddWithValue("id", recipe.Id);
        command.Parameters.AddWithValue("version", recipe.Version);
        command.Parameters.AddWithValue("submitter", submitterId);
        command.Parameters.AddWithValue("actor", member.Id);
        command.Parameters.AddWithValue("status", recipe.Status);
        command.Parameters.AddWithValue("reason", NpgsqlDbType.Text, (object?)recipe.Reason ?? DBNull.Value);
        command.Parameters.AddWithValue("title", recipe.Title);
        command.Parameters.AddWithValue("author", recipe.Author);
        command.Parameters.AddWithValue("section", recipe.Section);
        command.Parameters.AddWithValue("ingredients", recipe.Ingredients);
        command.Parameters.AddWithValue("directions", recipe.Directions);
        command.Parameters.AddWithValue("yield", recipe.Yield);
        command.Parameters.AddWithValue("temperature", recipe.Temperature);
        command.Parameters.AddWithValue("timing", recipe.Timing);
        command.Parameters.AddWithValue("story", recipe.Story);
        return await command.ExecuteNonQueryAsync(token) == 1;
    }
}
