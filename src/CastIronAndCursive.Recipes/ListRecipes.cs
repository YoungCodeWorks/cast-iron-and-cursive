using CastIronAndCursive.Family;
using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Recipes;

internal sealed record RecipeCollection(List<Recipe> Published, List<Recipe> Mine, List<Recipe> Pending);

internal static class ListRecipes
{
    internal static void Map(RouteGroupBuilder routes) =>
        routes.MapGet("", HandleAsync)
            .WithName(nameof(ListRecipes))
            .WithSummary("List published recipes, your own latest revisions and any submissions you can review.")
            .Produces<RecipeCollection>()
            .Produces<RecipeError>(401);

    private static async Task<IResult> HandleAsync(
        HttpContext context, ICurrentMember currentMember, DbContext db, CancellationToken token)
    {
        var member = await currentMember.GetAsync(context, token);
        if (member is null) return RecipeError.Result(401, "Sign in to view the cookbook.");

        var query =
            from item in RecipeRows.Visible(db, member)
            join submitter in MemberQueries.NamesForFamily(db, member.FamilyId) on item.Revision.SubmitterId equals submitter.Id
            orderby item.Revision.ChangedAt, item.Revision.RecipeId
            select new { item.Revision, item.Published, item.Editable, submitter.Name };

        var published = new List<Recipe>();
        var mine = new List<Recipe>();
        var pending = new List<Recipe>();
        await foreach (var row in query.AsAsyncEnumerable().WithCancellation(token))
        {
            var recipe = RecipeRows.Read(row.Revision, row.Name);
            if (row.Published) published.Add(recipe);
            if (!row.Editable) continue;
            if (row.Revision.SubmitterId == member.Id) mine.Add(recipe);
            if (member.CanReview && recipe.Status == "pending") pending.Add(recipe);
        }
        return Results.Ok(new RecipeCollection(published, mine, pending));
    }
}
