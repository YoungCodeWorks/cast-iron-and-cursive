using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Npgsql;
using Xunit;

public sealed class CookbookFixture : IAsyncLifetime
{
    private WebApplication? google;
    private DistributedApplication? app;
    public NpgsqlDataSource Database { get; private set; } = null!;
    public Uri Web { get; private set; } = null!;
    public string Provider => google!.Urls.Single();

    public async Task InitializeAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var token = timeout.Token;
        google = await StartIdentityProvider(token);
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(token);
        var web = builder.Resources.OfType<IResourceWithEnvironment>().Single(r => r.Name == "web");
        builder.CreateResourceBuilder(web)
            .WithEnvironment("Authentication__Google__ClientId", "synthetic-client")
            .WithEnvironment("Authentication__Google__ClientSecret", "synthetic-secret")
            .WithEnvironment("Authentication__Google__TestOrigin", Provider)
            .WithEnvironment("Family__OwnerEmail", "owner@example.test")
            .WithEnvironment("Family__Name", "The Orchard Table");

        app = await builder.BuildAsync(token);
        await app.StartAsync(token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("cookbook", token);
        Database = NpgsqlDataSource.Create((await app.GetConnectionStringAsync("cookbook", token))!);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("web", token);
        Web = app.GetEndpoint("web", "http");
    }

    public HttpClient Session()
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = Web };
        client.DefaultRequestHeaders.Add("X-Cast-Iron-Cursive", "1");
        return client;
    }

    public async Task Login(HttpClient client, string subject = "owner", bool allowed = true)
    {
        using var challenge = await client.GetAsync("/auth/google");
        var redirect = challenge.Headers.Location!;
        Assert.Equal(Provider, redirect.GetLeftPart(UriPartial.Authority));
        using var consent = await client.GetAsync(QueryHelpers.AddQueryString(redirect.AbsoluteUri, "identity", subject));
        var callback = consent.Headers.Location!;
        Assert.Equal(Web.Authority, callback.Authority);
        using var finish = await client.GetAsync(callback);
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
        if (Database is not null) await Database.DisposeAsync();
        if (app is not null) await app.DisposeAsync();
        if (google is not null) await google.DisposeAsync();
    }
}
