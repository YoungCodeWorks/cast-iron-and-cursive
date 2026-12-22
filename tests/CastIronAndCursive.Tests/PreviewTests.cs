using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Npgsql;
using Xunit;

[CollectionDefinition("Local preview", DisableParallelization = true)]
public class PreviewCollection;

[Collection("Local preview")]
public class PreviewTests
{
    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task SamplesAreRestrictedToLocalDevelopment(string environment)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var token = timeout.Token;
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(token);
        var web = builder.Resources.OfType<IResourceWithEnvironment>().Single(r => r.Name == "web");
        builder.CreateResourceBuilder(web)
            .WithEnvironment("DOTNET_ENVIRONMENT", environment)
            .WithEnvironment("ASPNETCORE_ENVIRONMENT", environment)
            .WithEnvironment("Authentication__Google__ClientId", "")
            .WithEnvironment("Authentication__Google__ClientSecret", "")
            .WithEnvironment("Family__OwnerEmail", "");
        await using var app = await builder.BuildAsync(token);
        await app.StartAsync(token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("web", token);
        using var client = new HttpClient { BaseAddress = app.GetEndpoint("web", "http") };
        const string organizer = "/api/preview/organizer";
        var session = await client.GetFromJsonAsync<JsonElement>("/api/me", token);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(organizer, null, token)).StatusCode);
        client.DefaultRequestHeaders.Add("X-Cast-Iron-Cursive", "1");
        if (environment == "Production")
        {
            Assert.False(session.GetProperty("preview").GetBoolean());
            Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync(organizer, null, token)).StatusCode);
            return;
        }

        Assert.True(session.GetProperty("preview").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync("/api/preview/owner", null, token)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync(organizer, null, token)).StatusCode);
        var book = await client.GetFromJsonAsync<JsonElement>("/api/recipes", token);
        Assert.Equal(3, book.GetProperty("published").GetArrayLength());
        Assert.Contains(book.GetProperty("published").EnumerateArray(), r =>
            r.GetProperty("title").GetString() == "Summer Peach Cobbler");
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

        await using var primary = NpgsqlDataSource.Create((await app.GetConnectionStringAsync("cookbook", token))!);
        await using var query = primary.CreateCommand("select to_regclass('public.families') is null");
        Assert.Equal(true, await query.ExecuteScalarAsync(token));

        if (Environment.GetEnvironmentVariable("CAST_IRON_AND_CURSIVE_BROWSER") == "1")
            await BrowserChecks.RunAsync("preview", client.BaseAddress);
    }
}
