using CastIronAndCursive.Family;
using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Recipes;

internal static class ReadRecipe
{
    internal static void Map(RouteGroupBuilder routes) =>
        routes.MapGet("/{id:guid}", HandleAsync)
            .WithName(nameof(ReadRecipe))
            .WithSummary("Get the latest approved revision of a family recipe.")
            .Produces<Recipe>()
            .Produces<RecipeError>(401)
            .Produces<RecipeError>(404);

    private static async Task<IResult> HandleAsync(
        Guid id, HttpContext context, ICurrentMember currentMember, DbContext db, CancellationToken token)
    {
        var member = await currentMember.GetAsync(context, token);
        if (member is null) return RecipeError.Result(401, "Sign in to view this recipe.");

        var (_, recipe) = await RecipeRows.LatestAsync(db, member.FamilyId, id, true, token);
        return recipe is null ? RecipeError.Result(404, "Recipe not found.") : Results.Ok(recipe);
    }
}
