using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

internal static class EmailProvider
{
    private sealed record Grant(string Subject, string Nonce, string Challenge, string Redirect);

    public static async Task<WebApplication> StartAsync(CancellationToken token, string defaultSubject)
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
            grants[code] = new Grant(query["identity"].FirstOrDefault() ?? request.Cookies["test-identity"] ?? defaultSubject,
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
                    ["sub"] = grant.Subject, ["nonce"] = grant.Nonce,
                    ["email"] = grant.Subject switch
                    {
                        "sam" or "unverified-sam" or "other-sam" => "sam@example.test",
                        "owner" or "unverified" or "other-owner" => "owner@example.test",
                        "guest" or "same-email-other-id" => "june@example.test",
                        _ => grant.Subject + "@example.test"
                    },
                    ["email_verified"] = grant.Subject is not ("unverified" or "unverified-sam")
                }
            });
            return Results.Ok(new { access_token = "test", token_type = "Bearer", id_token = jwt });
        });
        await provider.StartAsync(token);
        return provider;
    }
}
