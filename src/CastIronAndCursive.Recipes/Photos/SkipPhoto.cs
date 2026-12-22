using CastIronAndCursive.Family;
using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Recipes;

internal static class SkipPhoto
{
    internal static void Map(RouteGroupBuilder routes) =>
        routes.MapDelete("/{id:guid}/uploads/{uploadId:guid}", HandleAsync)
            .WithName(nameof(SkipPhoto))
            .WithSummary("Skip an interrupted photo upload on your draft.")
            .WithDescription("Use the upload UUID and starting version from the original PUT. " +
                "Returns the draft without that photo whether or not the upload finished. Other edits conflict.")
            .Produces<Recipe>()
            .Produces<RecipeError>(400)
            .Produces<RecipeError>(401)
            .Produces<RecipeError>(404)
            .Produces<RecipeError>(409);

    private static async Task<IResult> HandleAsync(Guid id, Guid uploadId, int version, HttpContext context,
        ICurrentMember currentMember, DbContext db, CancellationToken token)
    {
        var member = await currentMember.GetAsync(context, token);
        if (member is null) return RecipeError.Result(401, "Sign in to skip a photo.");
        if (uploadId == Guid.Empty || version < 1) return RecipeError.Result(400, "Specify the upload and draft version.");

        while (true)
        {
            var row = await RecipeRows.LatestSubmissionAsync(db, member, id, token);
            if (row is null) return RecipeError.Result(404, "Draft not found.");
            if (row.Status != "draft") return ChangeRecipe.Conflict();
            var draft = RecipeRows.Read(row, member.Name);
            var delta = row.Version - version;
            if (delta is 1 or 2 && row.SkippedUploadId == uploadId)
                return Results.Ok(draft);
            if (delta == 1 && row.UploadId == uploadId)
                draft = draft with { Photos = draft.Photos[..^1] };
            else if (delta != 0)
                return ChangeRecipe.Conflict();

            var next = draft with { Version = row.Version + 1 };
            if (await ChangeRecipe.AppendAsync(db, member, member.Id, next, token, skippedUploadId: uploadId))
                return Results.Ok(next);
            db.ChangeTracker.Clear();
        }
    }
}
