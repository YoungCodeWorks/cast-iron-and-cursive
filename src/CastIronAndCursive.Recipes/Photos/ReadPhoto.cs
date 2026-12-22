using CastIronAndCursive.Family;
using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Recipes;

internal static class ReadPhoto
{
    internal static void Map(RouteGroupBuilder routes) =>
        routes.MapGet("/{id:guid}/photos/{photoId:guid}", HandleAsync)
            .WithName(nameof(ReadPhoto))
            .WithSummary("Read a photo from a recipe revision visible to you.")
            .WithDescription("Returns a JPEG preview. Request original=true for the unmodified file.")
            .Produces<Stream>(200, "image/jpeg", "image/png", "image/webp")
            .Produces<RecipeError>(401)
            .Produces<RecipeError>(404)
            .Produces<RecipeError>(503);

    private static async Task<IResult> HandleAsync(Guid id, Guid photoId, bool? original, HttpContext context,
        ICurrentMember currentMember, DbContext db, PhotoBucket bucket, CancellationToken token)
    {
        var member = await currentMember.GetAsync(context, token);
        if (member is null) return RecipeError.Result(401, "Sign in to view photos.");
        var visible = await RecipeRows.Visible(db, member).AnyAsync(r =>
            r.Revision.RecipeId == id && r.Revision.Photos.Any(p => p.PhotoId == photoId), token);
        if (!visible) return RecipeError.Result(404, "Photo not found.");
        if (!bucket.Configured) return PhotoBucket.Offline();

        var prefix = PhotoBucket.Prefix(member.FamilyId, id, photoId);
        try
        {
            var file = await bucket.GetAsync(prefix + (original == true ? "/original" : "/preview"), token);
            context.Response.RegisterForDispose(file);
            context.Response.Headers.XContentTypeOptions = "nosniff";
            context.Response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
            return Results.Stream(file.ResponseStream, file.Headers.ContentType);
        }
        catch (Exception ex) when (PhotoBucket.Unavailable(ex))
        {
            return PhotoBucket.Offline();
        }
    }
}
