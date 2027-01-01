using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

public partial class PreviewTests
{
    private static async Task<DistributedApplication> BuildAsync(string environment, CancellationToken token,
        string? issuer = null)
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(token);
        if (environment == "Production")
        {
            var key = builder.AddParameter("session-certificate", SessionKeyTests.CreateCertificate, secret: true);
            builder.CreateResourceBuilder(builder.Resources.OfType<IResourceWithEnvironment>().Single(r => r.Name == "api"))
                .WithEnvironment("SessionKeys__ActiveCertificate", "A")
                .WithEnvironment("SessionKeys__CertificateA", key);
            var migrations = builder.Resources.OfType<ExecutableResource>().Single(r => r.Name == "migrations");
            builder.CreateResourceBuilder(migrations).WithArgs(Migration.InitialDatabase);
        }
        foreach (var resource in builder.Resources.OfType<IResourceWithEnvironment>().Where(r => r.Name is "api" or "migrations"))
            builder.CreateResourceBuilder(resource)
                .WithEnvironment("DOTNET_ENVIRONMENT", environment)
                .WithEnvironment("ASPNETCORE_ENVIRONMENT", environment)
                .WithEnvironment("Authentication__Descope__PublicOrigin", environment == "Production" ? "https://cookbook.example.test" : "")
                .WithEnvironment("Family__OwnerEmail", "")
                .WithEnvironment("Authentication__Descope__Enabled", issuer is not null || environment == "Production" ? "true" : "false")
                .WithEnvironment("Authentication__Descope__Issuer", issuer ?? "https://api.descope.com/PTest")
                .WithEnvironment("Authentication__Descope__ClientId", "test-app")
                .WithEnvironment("Authentication__Descope__ClientSecret", "test-secret");
        return await builder.BuildAsync(token);
    }

    [BrowserFact]
    [Trait("Category", "E2E")]
    public async Task RelativesCanBrowseLocalSamples()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var token = timeout.Token;
        await using var app = await BuildAsync("Development", token);
        await app.StartAsync(token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("web", token);
        await BrowserChecks.RunAsync("preview", app.GetEndpoint("web", "http"));
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task SamplesAreRestrictedToLocalDevelopment(string environment)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var token = timeout.Token;
        await using var app = await BuildAsync(environment, token);
        await app.StartAsync(token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("api", token);
        using var client = new HttpClient { BaseAddress = app.GetEndpoint("api", "http") };
        const string organizer = "/api/preview/organizer";
        var session = await client.GetFromJsonAsync<JsonElement>("/api/me", token);
        Assert.Equal(environment == "Production", session.GetProperty("descopeEnabled").GetBoolean());
        Assert.Equal(JsonValueKind.Null, session.GetProperty("cookbooks").ValueKind);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(organizer, null, token)).StatusCode);
        client.DefaultRequestHeaders.Add("X-Cast-Iron-Cursive", "1");
        if (environment == "Production")
        {
            Assert.False(session.GetProperty("preview").GetBoolean());
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync(organizer, null, token)).StatusCode);
            await using var empty = CookbookFixture.OpenDatabase((await app.GetConnectionStringAsync("cookbook", token))!);
            Assert.NotEmpty(await empty.Database.GetPendingMigrationsAsync(token));
            return;
        }

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/auth/descope", token)).StatusCode);
        Assert.True(session.GetProperty("preview").GetBoolean());
        using var remote = new HttpClient { BaseAddress = app.GetEndpoint("api", "http") };
        remote.DefaultRequestHeaders.Add("X-Forwarded-For", "192.0.2.1");
        Assert.Equal(HttpStatusCode.NotFound, (await remote.GetAsync("/api/me", token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync("/api/preview/owner", null, token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync(organizer, null, token)).StatusCode);
        var sample = await client.GetFromJsonAsync<JsonElement>("/api/me", token);
        Assert.Equal(JsonValueKind.Null, sample.GetProperty("cookbooks").ValueKind);
        var book = await client.GetFromJsonAsync<JsonElement>("/api/recipes", token);
        var credits = book.GetProperty("published").EnumerateArray().ToDictionary(
            recipe => recipe.GetProperty("author").GetString()!,
            recipe => recipe.GetProperty("submitter").GetString());
        Assert.Equal(3, credits.Count);
        Assert.Equal("Sam", credits["Nell"]);
        Assert.Contains(book.GetProperty("published").EnumerateArray(), r =>
            r.GetProperty("title").GetString() == "Summer Peach Cobbler");
        Assert.Equal("Sam", credits["Aunt June"]);
        Assert.Equal("Lou", credits["Grandpa Ray"]);
        var pending = Assert.Single(book.GetProperty("pending").EnumerateArray());
        Assert.Contains("1 1/2 cups cold water", pending.GetProperty("ingredients").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/members", token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/logout", null, token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/recipes", token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/preview/contributor", null, token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/members", token)).StatusCode);
        var personal = await client.GetFromJsonAsync<JsonElement>("/api/recipes", token);
        Assert.Empty(personal.GetProperty("pending").EnumerateArray());
        Assert.Contains(personal.GetProperty("mine").EnumerateArray(), r =>
            r.GetProperty("id").GetGuid() == pending.GetProperty("id").GetGuid());

        await using var primary = CookbookFixture.OpenDatabase((await app.GetConnectionStringAsync("cookbook", token))!);
        Assert.False(await primary.GetService<IRelationalDatabaseCreator>().HasTablesAsync(token));
    }
}
