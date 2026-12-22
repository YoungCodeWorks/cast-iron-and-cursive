using Amazon.S3;
using Amazon.S3.Model;

namespace CastIronAndCursive.Recipes;

internal sealed class PhotoBucket : IDisposable
{
    private readonly AmazonS3Client? client;
    private readonly string? bucket;
    private readonly ILogger<PhotoBucket> logger;
    internal bool Configured => client is not null;

    public PhotoBucket(IConfiguration configuration, IHostEnvironment environment, ILogger<PhotoBucket> logger)
    {
        this.logger = logger;
        var photos = configuration.GetSection("Photos");
        bucket = photos["Bucket"];
        if (string.IsNullOrWhiteSpace(bucket) || string.IsNullOrWhiteSpace(photos["AccessKey"]) ||
            string.IsNullOrWhiteSpace(photos["SecretKey"]) ||
            !Uri.TryCreate(photos["Endpoint"], UriKind.Absolute, out var endpoint) ||
            !(endpoint.Scheme == "https" || (environment.IsDevelopment() && endpoint.IsLoopback && endpoint.Scheme == "http")))
            return;

        client = new AmazonS3Client(photos["AccessKey"], photos["SecretKey"], ClientConfig(photos, endpoint));
    }

    internal static AmazonS3Config ClientConfig(IConfiguration photos, Uri endpoint) => new()
    {
        ServiceURL = endpoint.AbsoluteUri,
        AuthenticationRegion = photos["Region"] ?? "us-east-1",
        ForcePathStyle = photos.GetValue<bool>("ForcePathStyle"),
        MaxErrorRetry = 1
    };

    internal static string Prefix(Guid family, Guid recipe, Guid photo) => $"{family:N}/{recipe:N}/{photo:N}";

    internal async Task PutAsync(string key, Stream body, string contentType, CancellationToken token) =>
        await client!.PutObjectAsync(new PutObjectRequest
        {
            BucketName = bucket, Key = key, InputStream = body, ContentType = contentType,
            UseChunkEncoding = false, AutoCloseStream = false
        }, token);

    internal Task<GetObjectResponse> GetAsync(string key, CancellationToken token) =>
        client!.GetObjectAsync(bucket, key, token);

    internal async Task DiscardAsync(string prefix)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            await Task.WhenAll(client!.DeleteObjectAsync(bucket, prefix + "/original", timeout.Token),
                client.DeleteObjectAsync(bucket, prefix + "/preview", timeout.Token));
        }
        catch (Exception ex) when (Unavailable(ex) || ex is OperationCanceledException)
        {
            logger.LogWarning("Could not clean up a partial photo upload. Check the private bucket for unreferenced objects.");
        }
    }

    internal static bool Unavailable(Exception ex) =>
        ex is Amazon.Runtime.AmazonClientException or Amazon.Runtime.AmazonServiceException or HttpRequestException or IOException;

    internal static IResult Offline() =>
        RecipeError.Result(503, "Photo storage is unavailable. Try again later or continue with a typed recipe.");

    public void Dispose() => client?.Dispose();
}
