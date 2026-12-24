using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CastIronAndCursive.Family;

public static class FamilyModule
{
    internal const string SampleIssuer = "urn:cookbook:preview";

    public static string SessionCookie(bool preview) =>
        preview ? "CastIronAndCursive.Preview" : "CastIronAndCursive.Session";

    public static void AddFamilyAccess(this WebApplicationBuilder builder, bool preview, bool export)
    {
        builder.Services.AddScoped<CurrentMember>();
        builder.Services.AddScoped<ICurrentMember>(services => services.GetRequiredService<CurrentMember>());

        var auth = builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            options.Cookie.Name = SessionCookie(preview);
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            options.ExpireTimeSpan = TimeSpan.FromDays(30);
            options.SlidingExpiration = true;
        });

        DescopeSignIn.Configure(auth, builder, preview, export);
    }

    public static void UseFamilyAccess(this WebApplication app)
    {
        DescopeSignIn.UsePublicOrigin(app);
        app.UseAuthentication();
        app.Use(async (context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/api") &&
                context.Request.Headers.TryGetValue("X-Cookbook-Member", out var expected) &&
                (!Guid.TryParse(expected, out var id) ||
                 !Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var active) || active != id))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }
            await next();
        });
    }

    public static void MapFamilyAccess(this WebApplication app, bool preview)
    {
        var api = app.MapGroup("/api").WithTags("Family");
        SessionEndpoints.Map(api, preview);
        DescopeSignIn.Map(app, api);
        if (preview && !app.Services.GetRequiredService<DescopeSettings>().Enabled)
            EnterPreview.Map(api);
        SelectCookbook.Map(api);

        AcceptInvitation.Map(api);
        var organizers = api.MapGroup("").AddEndpointFilter(Organizer.RequireAsync);
        ListMembers.Map(organizers);
        IssueInvitation.Map(organizers);
        RevokeInvitation.Map(organizers);
        ContributorAccess.Map(organizers);
    }

    public static Task<bool> HasFamiliesAsync(DbContext db, CancellationToken token = default) =>
        db.Set<FamilyRow>().AnyAsync(token);

    public static bool HasFamilies(DbContext db) => db.Set<FamilyRow>().Any();

    public static void AddPreviewFamily(DbContext db, Guid book, Guid sam, Guid lou)
    {
        db.Add(new FamilyRow { Id = book, Name = "The Orchard Table" });
        db.AddRange(
            new MemberRow
            {
                Id = sam, FamilyId = book, Name = "Sam", Role = "organizer",
                DescopeIssuer = SampleIssuer, DescopeSubject = "organizer"
            },
            new MemberRow
            {
                Id = lou, FamilyId = book, Name = "Lou", Role = "contributor",
                DescopeIssuer = SampleIssuer, DescopeSubject = "contributor"
            });
    }

    public static bool UsePreview(IConfiguration config, IHostEnvironment environment)
    {
        if (!environment.IsDevelopment() ||
            !string.IsNullOrWhiteSpace(config["Authentication:Descope:PublicOrigin"]) ||
            !string.IsNullOrWhiteSpace(config["Family:OwnerEmail"]) ||
            string.IsNullOrWhiteSpace(config.GetConnectionString("preview")))
            return false;

        var sample = new NpgsqlConnectionStringBuilder(config.GetConnectionString("preview"));
        var primary = new NpgsqlConnectionStringBuilder(config.GetConnectionString("cookbook"));
        return sample.Database == "cookbook_preview" && primary.Database == "cookbook" &&
            sample.Host is "localhost" or "127.0.0.1" or "::1" &&
            sample.Host == primary.Host && sample.Port == primary.Port;
    }

    public static bool IsLocal(HttpContext context) =>
        context.Request.Host.Host is "localhost" or "127.0.0.1" or "[::1]" &&
        context.Connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip) &&
        context.Request.Headers.GetCommaSeparatedValues("X-Forwarded-For")
            .All(value => IPAddress.TryParse(value, out var peer) && IPAddress.IsLoopback(peer));
}
