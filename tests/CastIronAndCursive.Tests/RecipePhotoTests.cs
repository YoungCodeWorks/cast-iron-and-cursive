using System.Net;
using System.Net.Http.Json;
using Amazon.S3;
using Amazon.S3.Model;
using CastIronAndCursive.Family;
using CastIronAndCursive.Recipes;
using Microsoft.Extensions.Configuration;
using SkiaSharp;
using Xunit;

public class PhotoBucketTests
{
    [Theory]
    [InlineData(null, "family-album.storage.example.test", "/card")]
    [InlineData("true", "storage.example.test", "/family-album/card")]
    public async Task BucketRequestsUseTheConfiguredAddressStyle(string? pathStyle, string host, string path)
    {
        var settings = new ConfigurationManager { ["Region"] = "auto", ["ForcePathStyle"] = pathStyle };
        var config = PhotoBucket.ClientConfig(settings, new Uri("https://storage.example.test"));
        using var client = new AmazonS3Client("synthetic", "synthetic", config);
        var url = new Uri(await client.GetPreSignedURLAsync(new GetPreSignedUrlRequest
        {
            BucketName = "family-album", Key = "card", Expires = DateTime.UtcNow.AddMinutes(1)
        }));
        Assert.Equal(host, url.Host);
        Assert.Equal(path, url.AbsolutePath);
        Assert.Contains("/auto/s3/", Uri.UnescapeDataString(url.Query));
    }
}

public partial class AppHostTests
{
    private sealed class PausedPhoto(byte[] bytes) : HttpContent
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Resume { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override bool TryComputeLength(out long length)
        {
            length = bytes.Length;
            return true;
        }

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
        {
            await stream.WriteAsync(bytes.AsMemory(0, 1));
            await stream.FlushAsync();
            Started.SetResult();
            await Resume.Task.WaitAsync(TimeSpan.FromSeconds(30));
            await stream.WriteAsync(bytes.AsMemory(1));
        }
    }

    [Fact]
    public async Task SlowUploadAllowsOtherRecipesAndOverlappingRetriesToFinish()
    {
        using var author = fixture.Session();
        await fixture.Login(author);
        var path = $"/api/recipes/{Guid.NewGuid()}";
        var other = $"/api/recipes/{Guid.NewGuid()}";
        foreach (var draft in new[] { path, other })
            await Read(await author.PutAsJsonAsync(draft, new { action = "save", version = 0 }));
        var url = $"{path}/uploads/{Guid.NewGuid()}?version=1&kind=card";
        var card = Card();
        using var paused = new PausedPhoto(card);
        paused.Headers.ContentType = new("image/jpeg");
        var first = author.PutAsync(url, paused);
        await paused.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            var separate = await Read(await Upload(author, $"{other}/uploads/{Guid.NewGuid()}?version=1&kind=dish", card)
                .WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.Single(separate.GetProperty("photos").EnumerateArray());
            var retry = await Read(await Upload(author, url, card).WaitAsync(TimeSpan.FromSeconds(10)));
            paused.Resume.SetResult();
            var original = await Read(await first);
            Assert.Equal(retry.GetRawText(), original.GetRawText());
            Assert.Single(original.GetProperty("photos").EnumerateArray());
            Assert.Equal(HttpStatusCode.Conflict, (await Upload(author,
                $"{path}/uploads/{Guid.NewGuid()}?version=1&kind=card", card)).StatusCode);
        }
        finally
        {
            paused.Resume.TrySetResult();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SkipResolvesAnInterruptedUploadOnceAndPreservesOtherEdits(bool committed)
    {
        using var author = fixture.Session();
        await fixture.Login(author);
        using var other = await Contributor(author, "Other contributor");
        var path = $"/api/recipes/{Guid.NewGuid()}";
        await Read(await author.PutAsJsonAsync(path, new { action = "save", version = 0, title = "Two pages" }));
        var card = Card();
        var first = await Read(await Upload(author, $"{path}/uploads/{Guid.NewGuid()}?version=1&kind=card", card));
        var url = $"{path}/uploads/{Guid.NewGuid()}?version=2";
        if (committed) await Read(await Upload(author, url + "&kind=card", card));
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync(url)).StatusCode);
        var after = await Read(await author.DeleteAsync(url));
        Assert.Equal(first.GetProperty("photos").GetRawText(), after.GetProperty("photos").GetRawText());
        Assert.Equal(after.GetRawText(), (await Read(await author.DeleteAsync(url))).GetRawText());
        Assert.Equal(HttpStatusCode.Conflict, (await Upload(author, url + "&kind=card", card)).StatusCode);
        await Read(await author.PutAsJsonAsync(path, new
        {
            action = "save", version = after.GetProperty("version"), title = "One page"
        }));
        Assert.Equal(HttpStatusCode.Conflict, (await author.DeleteAsync(url)).StatusCode);
    }

    private static byte[] Card()
    {
        using var surface = SKSurface.Create(new SKImageInfo(2000, 1000));
        surface.Canvas.Clear(SKColors.White);
        using var paint = new SKPaint { Color = SKColors.Blue };
        surface.Canvas.DrawRect(SKRect.Create(1000, 1000), paint);
        using var image = surface.Snapshot();
        using var jpeg = image.Encode(SKEncodedImageFormat.Jpeg, 90);
        byte[] orientation = Convert.FromHexString(
            "FFE100224578696600004D4D002A00000008000101120003000000010006000000000000");
        return [0xff, 0xd8, .. orientation, .. jpeg.ToArray().Skip(2)];
    }

    private static Task<HttpResponseMessage> Upload(HttpClient client, string url, byte[] bytes, string type = "image/jpeg")
    {
        var body = new ByteArrayContent(bytes);
        body.Headers.ContentType = new(type);
        return client.PutAsync(url, body);
    }

    [Fact]
    public async Task UploadRejectsBadImagesWithoutChangingTheDraft()
    {
        using var owner = fixture.Session();
        await fixture.Login(owner);
        var path = $"/api/recipes/{Guid.NewGuid()}";
        await Read(await owner.PutAsJsonAsync(path, new { action = "save", version = 0 }));
        var url = $"{path}/uploads/{Guid.NewGuid()}?version=1&kind=card";
        var card = Card();
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, (await Upload(owner, url, card, "image/svg+xml")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(owner, url, card, "image/png")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(owner, url, card[..100])).StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await Upload(owner, url, new byte[12 * 1024 * 1024 + 1])).StatusCode);
        using var wide = SKSurface.Create(new SKImageInfo(12001, 1));
        using var image = wide.Snapshot();
        using var oversized = image.Encode(SKEncodedImageFormat.Jpeg, 90);
        Assert.Equal(HttpStatusCode.BadRequest, (await Upload(owner, url, oversized.ToArray())).StatusCode);
        var manual = await Read(await owner.PutAsJsonAsync(path, new { action = "save", version = 1, title = "Type instead" }));
        Assert.Empty(manual.GetProperty("photos").EnumerateArray());
    }

    [Fact]
    public async Task CardCanBeReviewedManuallyWhenExtractionFails()
    {
        using var owner = fixture.Session();
        await fixture.Login(owner);
        using var contributor = await Contributor(owner, "Card collector");
        var path = $"/api/recipes/{Guid.NewGuid()}";
        await Read(await contributor.PutAsJsonAsync(path, new { action = "save", version = 0, title = "Scones" }));
        var bytes = Card();
        var draft = await Read(await Upload(contributor, $"{path}/uploads/{Guid.NewGuid()}?version=1&kind=card", bytes));
        var photo = draft.GetProperty("photos")[0].GetProperty("id").GetGuid();
        var original = $"{path}/photos/{photo}?original=true";

        async Task<string> FailedTranscriptionAsync()
        {
            Assert.Equal(bytes, await contributor.GetByteArrayAsync(original));
            throw new TimeoutException("Synthetic extraction timeout");
        }
        await Assert.ThrowsAsync<TimeoutException>(FailedTranscriptionAsync);
        var dish = new { id = photo, kind = "dish", caption = "" };
        Assert.Equal(HttpStatusCode.BadRequest, (await contributor.PutAsJsonAsync(path,
            new { action = "submit", version = 2, photos = new[] { dish } })).StatusCode);
        await Read(await contributor.PutAsJsonAsync(path, new { action = "submit", version = 2 }));
        Assert.Equal(bytes, await owner.GetByteArrayAsync(original));
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(path,
            new { action = "approve", version = 3 })).StatusCode);
        var approved = await Read(await owner.PutAsJsonAsync(path,
            new { action = "approve", version = 3, ingredients = "½ tsp salt", directions = "Mix gently." }));
        Assert.Equal(photo, approved.GetProperty("photos")[0].GetProperty("id").GetGuid());
        Assert.Equal(bytes, await contributor.GetByteArrayAsync(original));
    }

    [Fact]
    public async Task PhotosFollowFamilyAndRevisionPermissionsThroughRetryAndReplacement()
    {
        using var owner = fixture.Session();
        await fixture.Login(owner);
        using var author = await Contributor(owner, "Photo contributor");
        using var reader = await Contributor(owner, "Photo reader");
        using var outsider = fixture.Session();
        await using var db = fixture.OpenCookbook();
        var other = new FamilyRow { Id = Guid.NewGuid(), Name = "Second kitchen" };
        db.Add(other);
        db.Add(new MemberRow { FamilyId = other.Id, Name = "Neighbor", Role = "organizer", DescopeIssuer = fixture.Provider, DescopeSubject = "neighbor" });
        await db.SaveChangesAsync();

        var recipeId = Guid.NewGuid();
        var path = $"/api/recipes/{recipeId}";
        var url = $"{path}/uploads/{Guid.NewGuid()}?version=1&kind=card";
        var card = Card();
        await Read(await author.PutAsJsonAsync(path, new { action = "save", version = 0 }));
        Assert.Equal(HttpStatusCode.NotFound, (await Upload(owner, url, card)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Upload(outsider, url, card)).StatusCode);
        var saved = await Read(await Upload(author, url, card));
        var retry = await Read(await Upload(author, url, card));
        Assert.Equal(saved.GetRawText(), retry.GetRawText());
        var photo = Assert.Single(saved.GetProperty("photos").EnumerateArray());
        var photoId = photo.GetProperty("id").GetGuid();
        var preview = $"{path}/photos/{photoId}";
        var original = preview + "?original=true";
        Assert.Equal(HttpStatusCode.Unauthorized, (await outsider.GetAsync(original)).StatusCode);
        await fixture.Login(outsider, "neighbor");
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(preview)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(preview)).StatusCode);
        Assert.Equal(card, await author.GetByteArrayAsync(original));
        var family = (await Read(await author.GetAsync("/api/me"))).GetProperty("member").GetProperty("familyId").GetGuid();
        using var anonymous = new HttpClient { BaseAddress = fixture.Photos };
        var key = $"recipe-photos/{family:N}/{recipeId:N}/{photoId:N}/original";
        Assert.Equal(HttpStatusCode.Forbidden, (await anonymous.GetAsync(key)).StatusCode);

        var fake = new { action = "save", version = 0, photos = new[] { photo } };
        Assert.Equal(HttpStatusCode.BadRequest, (await reader.PutAsJsonAsync($"/api/recipes/{Guid.NewGuid()}", fake)).StatusCode);
        await Read(await author.PutAsJsonAsync(path, new
        {
            action = "submit", version = 2, title = "Original card", ingredients = "½ tsp salt", directions = "Mix gently"
        }));
        Assert.Equal(HttpStatusCode.NotFound, (await reader.GetAsync(original)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(original)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Upload(author, url, card)).StatusCode);
        using var response = await owner.GetAsync(preview);
        Assert.True(response.Headers.CacheControl?.NoStore);
        using var bitmap = SKBitmap.Decode(await response.Content.ReadAsByteArrayAsync());
        Assert.Equal((800, 1600), (bitmap.Width, bitmap.Height));
        Assert.True(bitmap.GetPixel(400, 100).Red < 10);
        Assert.True(bitmap.GetPixel(400, 1500).Red > 245);
        await Read(await owner.PutAsJsonAsync(path, new { action = "approve", version = 3 }));
        Assert.Equal(card, await reader.GetByteArrayAsync(original));
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(original)).StatusCode);
        await Read(await author.PutAsJsonAsync(path, new { action = "save", version = 4, photos = Array.Empty<object>() }));
        var changed = await Read(await Upload(author, $"{path}/uploads/{Guid.NewGuid()}?version=5&kind=family", card));
        var replacement = changed.GetProperty("photos")[0].GetProperty("id").GetGuid();
        var updated = $"{path}/photos/{replacement}";
        await Read(await author.PutAsJsonAsync(path, new { action = "submit", version = 6 }));
        Assert.Equal(HttpStatusCode.NotFound, (await reader.GetAsync(updated)).StatusCode);
        Assert.Equal(card, await reader.GetByteArrayAsync(original));
        Assert.Equal(card, await owner.GetByteArrayAsync(updated + "?original=true"));
        await Read(await owner.PutAsJsonAsync(path, new { action = "return", version = 7, reason = "Check the caption" }));
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(updated)).StatusCode);
        await Read(await author.PutAsJsonAsync(path, new { action = "submit", version = 8 }));
        await Read(await owner.PutAsJsonAsync(path, new { action = "approve", version = 9 }));
        Assert.Equal(HttpStatusCode.NotFound, (await reader.GetAsync(original)).StatusCode);
        Assert.Equal(card, await reader.GetByteArrayAsync(updated + "?original=true"));
    }
}
