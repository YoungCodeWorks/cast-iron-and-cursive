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

        var revisions = db.Set<RecipeRevision>().AsNoTracking().Where(r => r.FamilyId == member.FamilyId);
        var approved = Latest(revisions.Where(r => r.Status == "approved"));
        var editable = Latest(revisions)
            .Where(r => r.SubmitterId == member.Id || (member.CanReview && r.Status == "pending"));
        var visible = approved.Select(r => new { Revision = r, Published = true })
            .Concat(editable.Select(r => new { Revision = r, Published = false }));
        var query =
            from item in visible
            join submitter in MemberQueries.NamesForFamily(db, member.FamilyId) on item.Revision.SubmitterId equals submitter.Id
            orderby item.Revision.ChangedAt, item.Revision.RecipeId
            select new { item.Revision, item.Published, submitter.Name };

        var published = new List<Recipe>();
        var mine = new List<Recipe>();
        var pending = new List<Recipe>();
        await foreach (var row in query.AsAsyncEnumerable().WithCancellation(token))
        {
            var recipe = RecipeRows.Read(row.Revision, row.Name);
            if (row.Published)
            {
                published.Add(recipe);
                continue;
            }
            if (row.Revision.SubmitterId == member.Id) mine.Add(recipe);
            if (member.CanReview && recipe.Status == "pending") pending.Add(recipe);
        }
        return Results.Ok(new RecipeCollection(published, mine, pending));
    }

    private static IQueryable<RecipeRevision> Latest(IQueryable<RecipeRevision> revisions) =>
        revisions.Where(r => !revisions.Any(newer => newer.RecipeId == r.RecipeId && newer.Version > r.Version));
}
