using CastIronAndCursive.Family;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Xunit;

public class DescopeProductionTests
{
    private static void Configure(IConfiguration config)
    {
        var settings = config.GetSection("Authentication:Descope");
        settings["Enabled"] = "true";
        settings["Issuer"] = "https://api.descope.com/PTest";
        settings["PublicOrigin"] = "https://cookbook.example.test";
        settings["ClientId"] = "test-app";
        settings["ClientSecret"] = "test-secret";
    }

    [Theory]
    [InlineData("Enabled", "false")]
    [InlineData("ClientSecret", "")]
    [InlineData("ClientId", "")]
    [InlineData("Issuer", "http://127.0.0.1")]
    [InlineData("Issuer", "https://api.descope.com")]
    [InlineData("Issuer", "https://descope.com.example.test/PTest")]
    [InlineData("PublicOrigin", "")]
    [InlineData("PublicOrigin", "https://localhost")]
    [InlineData("PublicOrigin", "http://cookbook.example.test")]
    [InlineData("PublicOrigin", "https://cookbook.example.test/path")]
    public void FamilyAccessRefusesUnsafeProductionSettings(string key, string value)
    {
        var config = new ConfigurationManager();
        Configure(config);
        config["Authentication:Descope:" + key] = value;
        Assert.Throws<InvalidOperationException>(() => DescopeSettings.Read(config, preview: false, development: false));
    }

    [Fact]
    public async Task ChallengeBehindThePrivateProxyUsesOnlyTheConfiguredPublicOrigin()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.Logging.ClearProviders();
        Configure(builder.Configuration);
        builder.AddFamilyAccess(preview: false, export: false);
        builder.Services.Configure<OpenIdConnectOptions>("Descope", options =>
            options.Configuration = new OpenIdConnectConfiguration { AuthorizationEndpoint = "https://id.example.test/authorize" });
        await using var app = builder.Build();
        app.UseFamilyAccess();
        app.Run(context => context.ChallengeAsync("Descope"));
        await using var scope = app.Services.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Scheme = "http";
        context.Request.Host = new HostString("private.example.test");
        context.Request.Path = "/auth/descope";
        context.Request.Headers["X-Forwarded-Host"] = "other.example.test";
        await ((IApplicationBuilder)app).Build()(context);
        var location = new Uri(context.Response.Headers.Location.ToString());
        Assert.Equal("https://cookbook.example.test/auth/descope/callback",
            QueryHelpers.ParseQuery(location.Query)["redirect_uri"].ToString());
        Assert.Equal(2, context.Response.Headers.SetCookie.Count);
        Assert.All(context.Response.Headers.SetCookie, cookie =>
        {
            Assert.Contains("; secure", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("; httponly", cookie, StringComparison.OrdinalIgnoreCase);
        });
    }
}
