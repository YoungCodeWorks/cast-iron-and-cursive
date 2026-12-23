using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using CastIronAndCursive.Database;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Xunit;

// Project-based Aspire hosts share build outputs. CI can run the published hosts concurrently.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

public sealed class CookbookFixture : IAsyncLifetime
{
    private WebApplication? google;
    private DistributedApplication? app;
    private string cookbook = null!;
    public Uri Web => app!.GetEndpoint("web", "http");
    public Uri Api { get; private set; } = null!;
    public Uri Photos { get; private set; } = null!;
    public string EmptyDatabase { get; private set; } = null!;
    public string MigrationBundle { get; private set; } = null!;
    public string ScriptDatabase { get; private set; } = null!;
    public string Provider => google!.Urls.Single();

    public async Task InitializeAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var token = timeout.Token;
        google = await StartIdentityProvider(token);
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(token);
        MigrationBundle = builder.Resources.OfType<ExecutableResource>().Single(r => r.Name == "migrations").Command;
        builder.CreateResourceBuilder(builder.Resources.OfType<PostgresServerResource>().Single())
            .AddDatabase("scripts");
        foreach (var resource in builder.Resources.OfType<IResourceWithEnvironment>().Where(r => r.Name is "api" or "migrations"))
            builder.CreateResourceBuilder(resource)
                .WithEnvironment("Authentication__Google__ClientId", "synthetic-client")
                .WithEnvironment("Authentication__Google__ClientSecret", "synthetic-secret")
                .WithEnvironment("Authentication__Google__TestOrigin", Provider)
                .WithEnvironment("Authentication__Google__PublicOrigin", "")
                .WithEnvironment("Family__OwnerEmail", "owner@example.test")
                .WithEnvironment("Family__Name", "The Orchard Table");

        app = await builder.BuildAsync(token);
        await app.StartAsync(token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("cookbook", token);
        cookbook = (await app.GetConnectionStringAsync("cookbook", token))!;
        await app.ResourceNotifications.WaitForResourceHealthyAsync("api", token);
        Api = app.GetEndpoint("api", "http");
        Photos = app.GetEndpoint("photos", "http");
        EmptyDatabase = (await app.GetConnectionStringAsync("preview", token))!;
        await app.ResourceNotifications.WaitForResourceHealthyAsync("scripts", token);
        ScriptDatabase = (await app.GetConnectionStringAsync("scripts", token))!;
        if (builder.Resources.Any(r => r.Name == "web"))
            await app.ResourceNotifications.WaitForResourceHealthyAsync("web", token);
    }

    internal CookbookDbContext OpenCookbook() => OpenDatabase(cookbook);

    internal static CookbookDbContext OpenDatabase(string connectionString) =>
        new(new DbContextOptionsBuilder<CookbookDbContext>().UseNpgsql(connectionString).Options);

    public HttpClient Session(System.Net.CookieContainer? cookies = null)
    {
        var client = new HttpClient(new HttpClientHandler
        {
            AllowAutoRedirect = false, CookieContainer = cookies ?? new()
        }) { BaseAddress = Api };
        client.DefaultRequestHeaders.Add("X-Cast-Iron-Cursive", "1");
        return client;
    }

    public async Task<Uri> BeginLogin(HttpClient client, string subject)
    {
        using var challenge = await client.GetAsync("/auth/google");
        var redirect = challenge.Headers.Location!;
        Assert.Equal(Provider, redirect.GetLeftPart(UriPartial.Authority));
        using var consent = await client.GetAsync(QueryHelpers.AddQueryString(redirect.AbsoluteUri, "identity", subject));
        var callback = consent.Headers.Location!;
        Assert.Equal(Api.Authority, callback.Authority);
        return callback;
    }

    public async Task Login(HttpClient client, string subject = "owner", bool allowed = true)
    {
        using var finish = await client.GetAsync(await BeginLogin(client, subject));
        Assert.Equal(allowed ? "/" : "/?auth=failed", finish.Headers.Location?.OriginalString);
    }

    private static async Task<WebApplication> StartIdentityProvider(CancellationToken token)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var stub = builder.Build();
        stub.MapGet("/authorize", (HttpRequest request) =>
        {
            var callback = new Uri(request.Query["redirect_uri"].ToString());
            if (!callback.IsLoopback || callback.AbsolutePath != "/signin-google")
                return Results.BadRequest();
            var subject = request.Query["identity"].FirstOrDefault() ?? "owner";
            return Results.Redirect(QueryHelpers.AddQueryString(callback.AbsoluteUri,
                new Dictionary<string, string?> { ["code"] = subject, ["state"] = request.Query["state"] }));
        });
        stub.MapPost("/token", async (HttpRequest request) =>
        {
            var form = await request.ReadFormAsync();
            return Results.Json(new { access_token = form["code"].ToString(), token_type = "Bearer" });
        });
        stub.MapGet("/userinfo", (HttpRequest request) =>
        {
            var id = request.Headers.Authorization.ToString()["Bearer ".Length..];
            return Results.Json(new
            {
                sub = id,
                email = (id == "unverified" ? "owner" : id) + "@example.test",
                email_verified = id != "unverified",
                name = "Test " + id
            });
        });
        await stub.StartAsync(token);
        return stub;
    }

    public async Task DisposeAsync()
    {
        if (app is not null) await app.DisposeAsync();
        if (google is not null) await google.DisposeAsync();
    }
}
