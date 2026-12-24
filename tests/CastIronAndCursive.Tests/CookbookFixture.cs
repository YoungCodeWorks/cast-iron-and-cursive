using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using CastIronAndCursive.Database;
using CastIronAndCursive.Family;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Xunit;

// Project-based Aspire hosts share build outputs. CI can run the published hosts concurrently.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

public sealed class CookbookFixture : IAsyncLifetime
{
    private WebApplication? provider;
    private DistributedApplication? app;
    private readonly string certificate = SessionKeyTests.CreateCertificate();
    private readonly string nextCertificate = SessionKeyTests.CreateCertificate();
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

        var key = builder.AddParameter("session-certificate", () => certificate, secret: true);
        var incoming = builder.AddParameter("next-session-certificate", () => nextCertificate, secret: true);
        builder.CreateResourceBuilder(builder.Resources.OfType<IResourceWithEnvironment>().Single(r => r.Name == "api"))
            .WithEnvironment("SessionKeys__Certificate", key)
            .WithEnvironment("SessionKeys__PreviousCertificate", incoming);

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

    private WebApplication RotatedReplica(string? previous)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Configuration["SessionKeys:Certificate"] = nextCertificate;
        builder.Configuration["SessionKeys:PreviousCertificate"] = previous;
        builder.Services.AddDbContext<CookbookDbContext>(options => options.UseNpgsql(cookbook));
        builder.AddFamilySessionKeys<CookbookDbContext>(preview: false);
        builder.Services.AddAuthentication().AddCookie();
        return builder.Build();
    }

    public async Task CheckNewCertificateAsync(System.Net.CookieContainer cookies, Guid guestId)
    {
        await using var replica = RotatedReplica(previous: null);
        var options = replica.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var cookie = cookies.GetCookies(Api)[FamilyModule.SessionCookie(preview: false)];
        var ticket = options.TicketDataFormat.Unprotect(cookie!.Value);
        Assert.Equal(guestId.ToString(), ticket?.Principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value);
    }

    public async Task RotateAndRestartApiAsync(CancellationToken token)
    {
        await using var replica = RotatedReplica(certificate);
        var manager = replica.Services.GetRequiredService<IKeyManager>();
        var original = Assert.Single(manager.GetAllKeys());
        Assert.NotNull(original.CreateEncryptor());
        var now = DateTimeOffset.UtcNow;
        var next = manager.CreateNewKey(now, now.AddDays(90));
        Assert.NotEqual(original.KeyId, next.KeyId);

        await using var db = OpenCookbook();
        Assert.Equal(2, await db.DataProtectionKeys.CountAsync(token));
        Assert.True(await db.DataProtectionKeys.AllAsync(k => k.Xml!.Contains("<encryptedSecret") &&
            !k.Xml.Contains("<masterKey"), token));
        await RestartApiAsync(token);
    }

    public async Task RestartApiAsync(CancellationToken token)
    {
        var events = app!.ResourceNotifications;
        var before = await events.WaitForResourceHealthyAsync("api", token);
        var started = before.Snapshot.StartTimeStamp ?? throw new InvalidOperationException("Missing API start time.");
        var result = await app.ResourceCommands.ExecuteCommandAsync(before.ResourceId, KnownResourceCommands.RestartCommand, token);
        Assert.True(result.Success, result.Message);
        await events.WaitForResourceAsync("api", e => e.Snapshot.StartTimeStamp > started &&
            e.Snapshot.State?.Text == KnownResourceStates.Running && e.Snapshot.HealthStatus == HealthStatus.Healthy, token);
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
