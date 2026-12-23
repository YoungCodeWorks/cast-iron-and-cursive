using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Aspire.Hosting;
using Aspire.Hosting.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

public partial class PreviewTests
{
    private sealed record Grant(string Subject, string Nonce, string Challenge, string Redirect);

    private static async Task<WebApplication> StartEmailProvider(CancellationToken token)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var provider = builder.Build();
        var grants = new ConcurrentDictionary<string, Grant>();
        var rsa = RSA.Create(2048);
        provider.Lifetime.ApplicationStopped.Register(rsa.Dispose);
        var key = new RsaSecurityKey(rsa) { KeyId = "test-signing-key" };
        var parameters = rsa.ExportParameters(false);
        string Origin() => provider.Urls.Single();
        provider.MapGet("/.well-known/openid-configuration", () => new
        {
            issuer = Origin(), authorization_endpoint = Origin() + "/authorize", token_endpoint = Origin() + "/token",
            jwks_uri = Origin() + "/keys", response_types_supported = new[] { "code" },
            id_token_signing_alg_values_supported = new[] { "RS256" }
        });
        provider.MapGet("/keys", () => new
        {
            keys = new[] { new { kty = "RSA", use = "sig", kid = key.KeyId, alg = "RS256",
                n = WebEncoders.Base64UrlEncode(parameters.Modulus!), e = WebEncoders.Base64UrlEncode(parameters.Exponent!) } }
        });
        provider.MapGet("/authorize", (HttpRequest request) =>
        {
            var query = request.Query;
            var redirect = new Uri(query["redirect_uri"].ToString());
            if (!redirect.IsLoopback || redirect.AbsolutePath != "/auth/descope/callback" ||
                query["client_id"] != "test-app" || query["scope"] != "openid email" ||
                query["response_type"] != "code" || query["code_challenge_method"] != "S256" ||
                query["prompt"] != "login")
                return Results.BadRequest();
            var code = Guid.NewGuid().ToString();
            grants[code] = new Grant(query["identity"].FirstOrDefault() ?? "guest",
                query["nonce"].ToString(), query["code_challenge"].ToString(), redirect.AbsoluteUri);
            return Results.Redirect(QueryHelpers.AddQueryString(redirect.AbsoluteUri,
                new Dictionary<string, string?> { ["code"] = code, ["state"] = query["state"] }));
        });
        provider.MapPost("/token", async (HttpRequest request) =>
        {
            var form = await request.ReadFormAsync();
            var challenge = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(form["code_verifier"].ToString())));
            if (!grants.TryRemove(form["code"].ToString(), out var grant) || grant.Challenge != challenge ||
                form["redirect_uri"] != grant.Redirect || form["client_id"] != "test-app" || form["client_secret"] != "test-secret")
                return Results.BadRequest();
            var jwt = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Issuer = Origin(), Audience = grant.Subject == "wrong-app" ? "another-app" : "test-app",
                Expires = DateTime.UtcNow.AddMinutes(5),
                SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256),
                Claims = new Dictionary<string, object>
                {
                    ["sub"] = grant.Subject, ["email"] = "june@example.test",
                    ["email_verified"] = grant.Subject != "unverified", ["nonce"] = grant.Nonce
                }
            });
            return Results.Ok(new { access_token = "test", token_type = "Bearer", id_token = jwt });
        });
        await provider.StartAsync(token);
        return provider;
    }

    [BrowserFact]
    [Trait("Category", "E2E")]
    public async Task PreviewEmailReturnsToTheSameDraft()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var token = timeout.Token;
        await using var provider = await StartEmailProvider(token);
        await using var app = await BuildAsync("Development", token, provider.Urls.Single());
        await app.StartAsync(token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("web", token);
        await BrowserChecks.RunAsync("email", app.GetEndpoint("web", "http"), provider.Urls.Single());
    }

    [Fact]
    public async Task PreviewEmailRequiresAnInvitedGuestAndExplicitConfirmation()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var token = timeout.Token;
        await using var provider = await StartEmailProvider(token);
        var issuer = provider.Urls.Single();
        await using var app = await BuildAsync("Development", token, issuer);
        await app.StartAsync(token);
        await app.ResourceNotifications.WaitForResourceHealthyAsync("api", token);
        var origin = app.GetEndpoint("api", "http");
        HttpClient Device()
        {
            var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = origin };
            client.DefaultRequestHeaders.Add("X-Cast-Iron-Cursive", "1");
            return client;
        }

        async Task<Uri> Begin(HttpClient device, string subject)
        {
            using var start = await device.GetAsync("/auth/descope");
            var url = start.Headers.Location!;
            Assert.Equal(issuer, url.GetLeftPart(UriPartial.Authority));
            using var consent = await device.GetAsync(QueryHelpers.AddQueryString(url.AbsoluteUri, "identity", subject));
            Assert.Equal(HttpStatusCode.Found, consent.StatusCode);
            return consent.Headers.Location!;
        }
        async Task Login(HttpClient device, string subject, bool allowed)
        {
            using var callback = await device.GetAsync(await Begin(device, subject));
            Assert.Equal(allowed ? "/" : "/?auth=email-failed", callback.Headers.Location?.OriginalString);
        }
        async Task<JsonElement> Session(HttpClient device) => await device.GetFromJsonAsync<JsonElement>("/api/me");
        async Task<Guid> Invite(HttpClient organizer, HttpClient device, string name)
        {
            using var issued = await organizer.PostAsJsonAsync("/api/invites", new { name });
            var invitation = await issued.Content.ReadFromJsonAsync<JsonElement>();
            using var accepted = await device.PostAsJsonAsync("/api/accept", new { token = invitation.GetProperty("token") });
            accepted.EnsureSuccessStatusCode();
            return invitation.GetProperty("memberId").GetGuid();
        }

        using var organizer = Device();
        using var phone = Device();
        using var second = Device();
        using var stranger = Device();
        Assert.True((await Session(phone)).GetProperty("descopeEnabled").GetBoolean());
        await Login(stranger, "guest", false);
        Assert.Equal(HttpStatusCode.Unauthorized, (await stranger.GetAsync("/api/recipes")).StatusCode);
        (await organizer.PostAsync("/api/preview/organizer", null)).EnsureSuccessStatusCode();
        Assert.Equal("/?auth=email-failed", (await organizer.GetAsync("/auth/descope")).Headers.Location?.OriginalString);
        var id = await Invite(organizer, phone, "June");
        await Login(phone, "unverified", false);
        await Login(phone, "wrong-app", false);
        await Login(phone, "guest", true);
        var pending = (await Session(phone)).GetProperty("pendingEmail");
        Assert.Equal("june@example.test", pending.GetProperty("email").GetString());
        Assert.False((await Session(phone)).GetProperty("member").GetProperty("linked").GetBoolean());
        await Login(second, "guest", false);
        Assert.Equal(HttpStatusCode.NoContent, (await phone.DeleteAsync("/api/me/email")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await phone.PostAsJsonAsync("/api/me/email", pending)).StatusCode);
        await Login(phone, "guest", true);
        Assert.Equal(HttpStatusCode.Conflict, (await phone.PostAsJsonAsync("/api/me/email", pending)).StatusCode);
        var confirmation = (await Session(phone)).GetProperty("pendingEmail");
        Assert.Equal(HttpStatusCode.NoContent, (await phone.PostAsJsonAsync("/api/me/email", confirmation)).StatusCode);
        await Login(second, "guest", true);
        Assert.Equal(id, (await Session(second)).GetProperty("member").GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.Forbidden, (await second.GetAsync("/api/members")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await organizer.PostAsync($"/api/members/{id}/invite", null)).StatusCode);

        await Login(stranger, "same-email-other-id", false);
        var other = await Invite(organizer, stranger, "Different guest");
        await Login(stranger, "guest", true);
        var duplicate = (await Session(stranger)).GetProperty("pendingEmail");
        Assert.Equal(HttpStatusCode.Conflict, (await stranger.PostAsJsonAsync("/api/me/email", duplicate)).StatusCode);
        var late = await Begin(stranger, "other");
        (await organizer.DeleteAsync($"/api/members/{other}/access")).EnsureSuccessStatusCode();
        Assert.Equal("/?auth=email-failed", (await stranger.GetAsync(late)).Headers.Location?.OriginalString);
        (await organizer.DeleteAsync($"/api/members/{id}/access")).EnsureSuccessStatusCode();
        foreach (var device in new[] { phone, second })
            Assert.Equal(HttpStatusCode.Unauthorized, (await device.GetAsync("/api/recipes")).StatusCode);
        await Login(second, "guest", false);
    }
}
