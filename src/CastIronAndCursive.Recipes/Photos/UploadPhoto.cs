using CastIronAndCursive.Family;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;

namespace CastIronAndCursive.Recipes;

internal static class UploadPhoto
{
    private const int MaxBufferedBytes = 72 * 1024 * 1024;
    private static readonly SemaphoreSlim Transfers = new(MaxBufferedBytes / PhotoPreview.MaxBytes);
    private static readonly SemaphoreSlim Decoding = new(1);

    internal static void Map(RouteGroupBuilder routes) =>
        routes.MapPut("/{id:guid}/uploads/{uploadId:guid}", HandleAsync)
            .WithName(nameof(UploadPhoto))
            .WithSummary("Append one photo to your saved draft and return its new revision.")
            .WithDescription("Send the draft version and kind (card, dish or family). Use a fresh upload UUID per file. " +
                "Retry the same UUID and version after an interrupted request. Maximum 12 stills, 12 MiB and 50 MP each.")
            .Accepts<Stream>("image/jpeg", "image/png", "image/webp")
            .Produces<Recipe>()
            .Produces<RecipeError>(400)
            .Produces<RecipeError>(401)
            .Produces<RecipeError>(403)
            .Produces<RecipeError>(404)
            .Produces<RecipeError>(409)
            .Produces<RecipeError>(413)
            .Produces<RecipeError>(415)
            .Produces<RecipeError>(503);

    private static async Task<IResult> HandleAsync(Guid id, Guid uploadId, int version, string kind,
        HttpContext context, ICurrentMember currentMember, DbContext db, PhotoBucket bucket, CancellationToken token)
    {
        var member = await currentMember.GetAsync(context, token);
        if (member is null) return RecipeError.Result(401, "Sign in to add photos.");
        if (uploadId == Guid.Empty || kind is not ("card" or "dish" or "family"))
            return RecipeError.Result(400, "Choose a valid photo type and upload identifier.");
        var draft = await RecipeRows.LatestSubmissionAsync(db, member, id, token);
        if (draft is null) return RecipeError.Result(404, "Draft not found.");
        if (draft.Status != "draft") return ChangeRecipe.Conflict();
        if (draft.Version != version) return ReplayOrConflict(draft);
        if (draft.Photos.Count >= 12) return RecipeError.Result(400, "Keep up to 12 photos per recipe.");
        var request = context.Request;
        if (request.ContentType is not ("image/jpeg" or "image/png" or "image/webp"))
            return RecipeError.Result(415, "Choose a JPEG, PNG or WebP photo.");
        if (request.ContentLength is not (> 0 and <= PhotoPreview.MaxBytes))
            return RecipeError.Result(413, "Send a nonempty photo of at most 12 MB with its length.");
        if (!bucket.Configured) return PhotoBucket.Offline();

        var photo = new RecipePhoto(Guid.NewGuid(), kind, "");
        var prefix = PhotoBucket.Prefix(member.FamilyId, id, photo.Id);
        if (!await Transfers.WaitAsync(TimeSpan.FromSeconds(15), token))
            return RecipeError.Result(503, "Photo uploads are busy. Please retry.");
        try
        {
            var bytes = new byte[request.ContentLength.Value];
            await request.Body.ReadExactlyAsync(bytes, token);
            using var preview = await DecodeAsync(bytes, request.ContentType, token);
            if (preview is null)
                return RecipeError.Result(400, "Choose a readable still photo up to 50 megapixels and 12,000 pixels per side.");
            using var original = new MemoryStream(bytes);
            using var thumbnail = preview.AsStream();
            await bucket.PutAsync(prefix + "/original", original, request.ContentType, token);
            await bucket.PutAsync(prefix + "/preview", thumbnail, "image/jpeg", token);
        }
        catch (Exception ex) when (PhotoBucket.Unavailable(ex) || ex is OperationCanceledException)
        {
            await bucket.DiscardAsync(prefix);
            return PhotoBucket.Offline();
        }
        finally
        {
            Transfers.Release();
        }

        var recipe = RecipeRows.Read(draft, member.Name);
        var next = recipe with { Version = version + 1, Photos = [.. recipe.Photos, photo] };
        if (await ChangeRecipe.AppendAsync(db, member, member.Id, next, CancellationToken.None, uploadId))
            return Results.Ok(next);
        await bucket.DiscardAsync(prefix);
        return ReplayOrConflict(await RecipeRows.LatestSubmissionAsync(db, member, id, token));

        IResult ReplayOrConflict(RecipeRevision? winner) =>
            winner is { Status: "draft" } && winner.Version == version + 1 && winner.UploadId == uploadId
                ? Results.Ok(RecipeRows.Read(winner, member.Name))
                : ChangeRecipe.Conflict();
    }

    private static async Task<SKData?> DecodeAsync(byte[] bytes, string contentType, CancellationToken token)
    {
        await Decoding.WaitAsync(token);
        try
        {
            return PhotoPreview.Create(bytes, contentType);
        }
        finally
        {
            Decoding.Release();
        }
    }
}
