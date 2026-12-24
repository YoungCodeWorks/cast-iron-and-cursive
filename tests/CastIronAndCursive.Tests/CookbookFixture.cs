using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using CastIronAndCursive.Database;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Xunit;

// Project-based Aspire hosts share build outputs. CI can run the published hosts concurrently.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

public sealed class CookbookFixture : IAsyncLifetime
{
    private WebApplication? provider;
    private DistributedApplication? app;
    private string cookbook = null!;
    public Uri Web => app!.GetEndpoint("web", "http");
    public Uri Api { get; private set; } = null!;
    public Uri Photos { get; private set; } = null!;
    public string EmptyDatabase { get; private set; } = null!;
    public string MigrationBundle { get; private set; } = null!;
    public string ScriptDatabase { get; private set; } = null!;
    public string Provider => provider!.Urls.Single();

    public async Task InitializeAsync()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var token = timeout.Token;
        provider = await EmailProvider.StartAsync(token, "owner");
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(token);
        MigrationBundle = builder.Resources.OfType<ExecutableResource>().Single(r => r.Name == "migrations").Command;
        builder.CreateResourceBuilder(builder.Resources.OfType<PostgresServerResource>().Single())
            .AddDatabase("scripts");
        foreach (var resource in builder.Resources.OfType<IResourceWithEnvironment>().Where(r => r.Name is "api" or "migrations"))
            builder.CreateResourceBuilder(resource)
                .WithEnvironment("Authentication__Descope__Enabled", "true")
                .WithEnvironment("Authentication__Descope__Issuer", Provider)
                .WithEnvironment("Authentication__Descope__ClientId", "test-app")
                .WithEnvironment("Authentication__Descope__ClientSecret", "test-secret")
                .WithEnvironment("Authentication__Descope__PublicOrigin", "")
                .WithEnvironment("Family__OwnerEmail", "owner@example.test")
                .WithEnvironment("Family__OwnerName", "  Sam Baker  ")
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
        using var challenge = await client.GetAsync("/auth/descope");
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
        Assert.Equal(allowed ? "/" : "/?auth=email-failed", finish.Headers.Location?.OriginalString);
    }

    public async Task LinkEmail(HttpClient client, string subject, bool conflict = false)
    {
        await Login(client, subject);
        var session = await client.GetFromJsonAsync<JsonElement>("/api/me");
        Assert.False(session.GetProperty("member").GetProperty("linked").GetBoolean());
        var id = session.GetProperty("pendingEmail").GetProperty("id").GetGuid();
        using var response = await client.PostAsJsonAsync("/api/me/email", new { id });
        Assert.Equal(conflict ? HttpStatusCode.Conflict : HttpStatusCode.NoContent, response.StatusCode);
    }

    public async Task DisposeAsync()
    {
        if (app is not null) await app.DisposeAsync();
        if (provider is not null) await provider.DisposeAsync();
    }
}
