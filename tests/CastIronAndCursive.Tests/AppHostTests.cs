using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using CastIronAndCursive.Family;
using CastIronAndCursive.Recipes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Xunit;

public partial class AppHostTests(CookbookFixture fixture) : IClassFixture<CookbookFixture>
{
    [BrowserFact]
    [Trait("Category", "E2E")]
    public async Task RelativesCanPublishFromMobileBrowsers()
    {
        using var client = fixture.Session();
        Assert.NotEqual(fixture.Api, fixture.Web);
        Assert.Contains("<title>Cast Iron &amp; Cursive</title>", await client.GetStringAsync(fixture.Web));
        await BrowserChecks.RunAsync("family", fixture.Web, fixture.Provider);
    }

    [Fact]
    public async Task ApiMatchesThePublishedContract()
    {
        using var client = fixture.Session();
        var contract = await client.GetStringAsync("/openapi/v1.json");
        var file = Path.GetFullPath("../../../../../docs/openapi.json", AppContext.BaseDirectory);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(await File.ReadAllTextAsync(file)), JsonNode.Parse(contract)),
            "The API contract changed. Regenerate docs/openapi.json with --openapi and review the diff.");
    }

    [Fact]
    public async Task DeploymentSqlCanBeAppliedTwice()
    {
        await using var db = CookbookFixture.OpenDatabase(fixture.ScriptDatabase);
        var script = db.GetService<IMigrator>().GenerateScript(options: MigrationsSqlGenerationOptions.Idempotent);
        await db.Database.ExecuteSqlRawAsync(script);
        await db.Database.ExecuteSqlRawAsync(script);
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(await db.Set<RecipeRevision>().AnyAsync());
    }

    [Fact]
    public async Task BundleCanMigrateConcurrentlyRepeatAndRollBack()
    {
        await using var db = CookbookFixture.OpenDatabase(fixture.EmptyDatabase);
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
        await Task.WhenAll(RunBundle(), RunBundle());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        await RunPreviewBundle(configuredPort: fixture.Api.Port);
        Assert.False(await FamilyModule.HasFamiliesAsync(db));
        Assert.False(await db.Set<RecipeRevision>().AnyAsync());

        await RunPreviewBundle(Migration.InitialDatabase);
        Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
        await RunPreviewBundle();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.True(await FamilyModule.HasFamiliesAsync(db));

        Task RunBundle()
        {
            var start = new ProcessStartInfo(fixture.MigrationBundle)
            {
                Environment =
                {
                    ["DOTNET_ENVIRONMENT"] = "Production",
                    ["ConnectionStrings__cookbook"] = fixture.EmptyDatabase
                }
            };
            return ExecuteBundle(start);
        }

        Task RunPreviewBundle(string? migration = null, int? configuredPort = null)
        {
            var configured = new NpgsqlConnectionStringBuilder(fixture.EmptyDatabase);
            var start = new ProcessStartInfo(fixture.MigrationBundle);
            start.Environment["DOTNET_ENVIRONMENT"] = "Development";
            start.Environment["Authentication__Descope__PublicOrigin"] = "";
            start.Environment["Family__OwnerEmail"] = "";
            if (migration is not null)
                start.ArgumentList.Add(migration);
            if (configuredPort is int port)
            {
                var target = new NpgsqlConnectionStringBuilder(fixture.EmptyDatabase);
                configured.Port = port;
                start.Environment["PGPASSWORD"] = target.Password;
                target.Remove("Password");
                start.ArgumentList.Add("--connection");
                start.ArgumentList.Add(target.ConnectionString);
            }
            start.Environment["ConnectionStrings__preview"] = configured.ConnectionString;
            configured.Database = "cookbook";
            start.Environment["ConnectionStrings__cookbook"] = configured.ConnectionString;
            return ExecuteBundle(start);
        }

        static async Task ExecuteBundle(ProcessStartInfo start)
        {
            using var bundle = Process.Start(start)!;
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));
            try
            {
                await bundle.WaitForExitAsync(timeout.Token);
            }
            finally
            {
                if (!bundle.HasExited) bundle.Kill(entireProcessTree: true);
            }
            Assert.Equal(0, bundle.ExitCode);
        }
    }

    [Fact]
    public async Task ApiIsHealthyWhenPostgresIsReady()
    {
        await using var db = fixture.OpenCookbook();
        Assert.True(await db.Database.CanConnectAsync());
        Assert.Equal("cookbook", db.Database.GetDbConnection().Database);
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        using var client = fixture.Session();
        Assert.Equal("Healthy", await client.GetStringAsync("/health"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/")).StatusCode);
        Assert.False((await Read(await client.GetAsync("/api/me"))).GetProperty("preview").GetBoolean());
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync("/api/preview/organizer", null)).StatusCode);
    }

    private static async Task<JsonElement> Read(HttpResponseMessage response)
    {
        using (response)
        {
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<JsonElement>();
        }
    }

    private static async Task<JsonElement> Invite(HttpClient owner, string name)
        => await Read(await owner.PostAsJsonAsync("/api/invites", new { name, role = "owner" }));

    private static Task<HttpResponseMessage> Accept(HttpClient client, JsonElement invite)
        => client.PostAsJsonAsync("/api/accept", new { token = invite.GetProperty("token") });

    private async Task<HttpClient> Contributor(HttpClient owner, string name)
    {
        var client = fixture.Session();
        (await Accept(client, await Invite(owner, name))).EnsureSuccessStatusCode();
        return client;
    }

    [Fact]
    public async Task DescopeRequiresMembershipAndLinksOnlyTheInvitedProfile()
    {
        using var owner = fixture.Session();
        using var outsider = fixture.Session();
        await fixture.Login(outsider, "unverified", allowed: false);
        await fixture.Login(outsider, "stranger", allowed: false);
        Assert.Equal(HttpStatusCode.Unauthorized, (await outsider.GetAsync("/api/recipes")).StatusCode);
        await fixture.Login(owner);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync("/auth/google")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync("/signin-google")).StatusCode);
        var ownerSession = await Read(await owner.GetAsync("/api/me"));
        Assert.False(ownerSession.GetProperty("googleEnabled").GetBoolean());
        Assert.True(ownerSession.GetProperty("descopeEnabled").GetBoolean());
        Assert.False(ownerSession.GetProperty("preview").GetBoolean());
        Assert.Equal("owner", ownerSession.GetProperty("member").GetProperty("role").GetString());
        Assert.Equal("The Orchard Table", ownerSession.GetProperty("familyName").GetString());
        Assert.Equal("Sam Baker", ownerSession.GetProperty("member").GetProperty("name").GetString());
        var draft = await Read(await owner.PutAsJsonAsync($"/api/recipes/{Guid.NewGuid()}", new
        {
            action = "save", version = 0, title = "Biscuits", author = "Aunt A", ingredients = "½ tsp salt"
        }));
        Assert.Equal("Sam Baker", draft.GetProperty("submitter").GetString());
        Assert.Equal("Aunt A", draft.GetProperty("author").GetString());
        await fixture.Login(outsider, "other-owner", allowed: false);
        await fixture.Login(outsider, "sam", allowed: false);
        using var member = await Contributor(owner, "Reader");
        var profile = (await Read(await member.GetAsync("/api/me"))).GetProperty("member");
        Assert.Equal("contributor", profile.GetProperty("role").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/members")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostAsJsonAsync("/api/invites", new { name = "Extra" })).StatusCode);
        await fixture.LinkEmail(member, "owner", conflict: true);
        await fixture.LinkEmail(member, "reader");
        (await member.PostAsync("/api/logout", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await member.GetAsync("/api/recipes")).StatusCode);

        using var returning = fixture.Session();
        await fixture.Login(returning, "reader");
        var linked = (await Read(await returning.GetAsync("/api/me"))).GetProperty("member");
        Assert.Equal(profile.GetProperty("id").GetGuid(), linked.GetProperty("id").GetGuid());
        Assert.True(linked.GetProperty("linked").GetBoolean());
        Assert.False(linked.GetProperty("canReview").GetBoolean());
        returning.DefaultRequestHeaders.Remove("X-Cast-Iron-Cursive");
        Assert.Equal(HttpStatusCode.Forbidden, (await returning.PostAsync("/api/logout", null)).StatusCode);
    }

    [Fact]
    public async Task OnlyOneDeviceCanRedeemTheLatestLiveLink()
    {
        using var owner = fixture.Session();
        await fixture.Login(owner);
        var first = await Invite(owner, "Avery");
        var id = first.GetProperty("memberId").GetGuid();
        var path = $"/api/members/{id}/invite";
        using var a = fixture.Session();
        using var b = fixture.Session();
        (await owner.DeleteAsync(path)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await Accept(a, first)).StatusCode);
        var expired = await Read(await owner.PostAsync(path, null));
        await using var db = fixture.OpenCookbook();
        Assert.Equal(1, await db.Set<MemberRow>().Where(m => m.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(m => m.InviteExpiresAt, DateTimeOffset.UtcNow.AddHours(-1))));
        Assert.Equal(HttpStatusCode.BadRequest, (await Accept(b, expired)).StatusCode);
        var replaced = await Read(await owner.PostAsync(path, null));
        var current = await Read(await owner.PostAsync(path, null));
        Assert.Equal(HttpStatusCode.BadRequest, (await Accept(a, replaced)).StatusCode);
        (await a.GetAsync("/api/me")).EnsureSuccessStatusCode();
        var attempts = await Task.WhenAll(Accept(a, current), Accept(b, current));
        Assert.Single(attempts, r => r.IsSuccessStatusCode);
        Assert.Single(attempts, r => r.StatusCode == HttpStatusCode.BadRequest);
        var sessions = await Task.WhenAll(a.GetAsync("/api/recipes"), b.GetAsync("/api/recipes"));
        Assert.Single(sessions, r => r.IsSuccessStatusCode);
    }

    [Fact]
    public async Task ReviewProtectsOriginalCreditFractionsAndPublishedRevisionsAcrossFamilies()
    {
        using var owner = fixture.Session();
        await fixture.Login(owner);
        using var author = await Contributor(owner, "Cousin B");
        using var reader = await Contributor(owner, "Reader C");
        await using var db = fixture.OpenCookbook();
        var family = new FamilyRow { Id = Guid.NewGuid(), Name = "Another table" };
        db.Add(family);
        db.Add(new MemberRow
        {
            FamilyId = family.Id, Name = "Other organizer", Role = "organizer", DescopeIssuer = fixture.Provider, DescopeSubject = "other"
        });
        await db.SaveChangesAsync();
        using var other = fixture.Session();
        await fixture.Login(other, "other");
        var memberId = (await Read(await author.GetAsync("/api/me"))).GetProperty("member").GetProperty("id").GetGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/members/{memberId}/invite", null)).StatusCode);
        Assert.DoesNotContain("Cousin B", await other.GetStringAsync("/api/members"));

        var id = Guid.NewGuid();
        var path = $"/api/recipes/{id}";
        const string original = "1 1/2 c flour\n½ tsp salt\n1 tbsp sugar";
        const string steps = "Mix gently.\nBake 350 till done.";
        object Change(string action, int version, string ingredients = original) => new
        {
            action, version, ingredients, title = "Card biscuits", author = "Aunt A",
            directions = steps, section = "Bread", submitter = "Impostor", story = "For Sunday"
        };

        var draft = await Read(await author.PutAsJsonAsync(path, Change("save", 0)));
        Assert.Equal("draft", draft.GetProperty("status").GetString());
        Assert.Equal("Cousin B", draft.GetProperty("submitter").GetString());
        Assert.DoesNotContain("Card biscuits", await reader.GetStringAsync("/api/recipes"));
        var submissions = await Task.WhenAll(author.PutAsJsonAsync(path, Change("submit", 1)), author.PutAsJsonAsync(path, Change("submit", 1)));
        Assert.Single(submissions, r => r.IsSuccessStatusCode);
        Assert.Single(submissions, r => r.StatusCode == HttpStatusCode.Conflict);
        var queue = (await Read(await owner.GetAsync("/api/recipes"))).GetProperty("pending");
        Assert.Single(queue.EnumerateArray(), item => item.GetProperty("id").GetGuid() == id);
        Assert.Equal(HttpStatusCode.NotFound, (await reader.GetAsync(path)).StatusCode);
        Assert.DoesNotContain("Card biscuits", await reader.GetStringAsync("/api/recipes"));
        Assert.DoesNotContain("Card biscuits", await other.GetStringAsync("/api/recipes"));
        Assert.False((await other.PutAsJsonAsync(path, Change("approve", 2))).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await author.PutAsJsonAsync(path, Change("approve", 2))).StatusCode);

        var decisions = await Task.WhenAll(owner.PutAsJsonAsync(path, Change("approve", 2)), owner.PutAsJsonAsync(path, Change("approve", 2)));
        Assert.Single(decisions, r => r.IsSuccessStatusCode);
        Assert.Single(decisions, r => r.StatusCode == HttpStatusCode.Conflict);
        var published = await Read(await reader.GetAsync(path));
        Assert.Equal("Cousin B", published.GetProperty("submitter").GetString());
        Assert.Equal("Aunt A", published.GetProperty("author").GetString());
        Assert.Equal(original, published.GetProperty("ingredients").GetString());
        Assert.Equal(steps, published.GetProperty("directions").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync(path)).StatusCode);
        Assert.DoesNotContain("Card biscuits", await other.GetStringAsync("/api/recipes"));
        Assert.False((await reader.PutAsJsonAsync(path, Change("save", 3))).IsSuccessStatusCode);

        var revision = original.Replace("½", "¼");
        (await author.PutAsJsonAsync(path, Change("submit", 3, revision))).EnsureSuccessStatusCode();
        Assert.Equal(original, (await Read(await reader.GetAsync(path))).GetProperty("ingredients").GetString());
        Assert.DoesNotContain("¼", (await Read(await reader.GetAsync("/api/recipes"))).GetProperty("published")
            .EnumerateArray().Single(r => r.GetProperty("id").GetGuid() == id).GetProperty("ingredients").GetString());
        (await owner.PutAsJsonAsync(path, new { action = "return", version = 4, reason = "Confirm the salt" })).EnsureSuccessStatusCode();
        Assert.Contains("Confirm the salt", await author.GetStringAsync("/api/recipes"));
        Assert.DoesNotContain("Confirm the salt", await reader.GetStringAsync("/api/recipes"));
        (await author.PutAsJsonAsync(path, Change("submit", 5, revision))).EnsureSuccessStatusCode();
        (await owner.PutAsJsonAsync(path, new { action = "approve", version = 6 })).EnsureSuccessStatusCode();
        Assert.Equal(revision, (await Read(await reader.GetAsync(path))).GetProperty("ingredients").GetString());
        (await author.PutAsJsonAsync(path, Change("submit", 7))).EnsureSuccessStatusCode();
        (await owner.PutAsJsonAsync(path, new { action = "archive", version = 8 })).EnsureSuccessStatusCode();
        Assert.Equal(revision, (await Read(await reader.GetAsync(path))).GetProperty("ingredients").GetString());
    }
}
