using System.Data;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CastIronAndCursive.Family;

internal static class GoogleSignIn
{
    private const string ChallengePath = "/auth/google";
    private const string CallbackPath = "/signin-google";
    private const string FailurePath = "/?auth=failed";

    public static void Map(WebApplication app) =>
        app.MapGet(ChallengePath, BeginGoogleAsync)
            .WithTags("Family")
            .WithName("BeginGoogleSignIn")
            .Produces(302);

    public static void Configure(AuthenticationBuilder auth, WebApplicationBuilder builder)
    {
        if (Enabled(builder.Configuration))
            auth.AddGoogle(options => ConfigureGoogle(options, builder));
    }

    public static bool Enabled(IConfiguration configuration) =>
        !string.IsNullOrWhiteSpace(configuration["Authentication:Google:ClientId"]) &&
        !string.IsNullOrWhiteSpace(configuration["Authentication:Google:ClientSecret"]);

    public static void UsePublicOrigin(WebApplication app)
    {
        var value = app.Configuration["Authentication:Google:PublicOrigin"];
        if (string.IsNullOrWhiteSpace(value))
            return;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var origin) || origin.Scheme != Uri.UriSchemeHttps ||
            origin.UserInfo.Length > 0 || !string.Equals(value.TrimEnd('/'), origin.GetLeftPart(UriPartial.Authority),
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Authentication:Google:PublicOrigin requires an HTTPS origin.");

        var host = HostString.FromUriComponent(origin);
        app.Use((context, next) =>
        {
            var request = context.Request;
            if (request.Path.StartsWithSegments(ChallengePath) || request.Path == CallbackPath)
            {
                request.Scheme = origin.Scheme;
                request.Host = host;
            }
            return next(context);
        });
    }

    private static void ConfigureGoogle(GoogleOptions options, WebApplicationBuilder builder)
    {
        var settings = builder.Configuration.GetSection("Authentication:Google");
        options.ClientId = settings["ClientId"]!;
        options.ClientSecret = settings["ClientSecret"]!;
        options.CallbackPath = CallbackPath;
        options.UsePkce = true;

        if (builder.Environment.IsDevelopment())
        {
            options.CorrelationCookie.SameSite = SameSiteMode.Lax;
            options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            if (settings["TestOrigin"] is { Length: > 0 } origin)
            {
                var endpoint = new Uri(origin, UriKind.Absolute);
                if (!endpoint.IsLoopback || endpoint.Scheme != Uri.UriSchemeHttp ||
                    !string.Equals(origin.TrimEnd('/'), endpoint.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase) ||
                    endpoint.UserInfo.Length > 0)
                    throw new InvalidOperationException("TestOrigin requires an HTTP loopback origin.");

                options.AuthorizationEndpoint = new Uri(endpoint, "/authorize").AbsoluteUri;
                options.TokenEndpoint = new Uri(endpoint, "/token").AbsoluteUri;
                options.UserInformationEndpoint = new Uri(endpoint, "/userinfo").AbsoluteUri;
            }
        }

        options.Events.OnCreatingTicket = ticket =>
        {
            if ((ticket.User.TryGetProperty("email_verified", out var verified) ||
                 ticket.User.TryGetProperty("verified_email", out verified)) &&
                verified.ValueKind == JsonValueKind.True)
                ticket.Identity!.AddClaim(new Claim("verified_email", "true"));
            return Task.CompletedTask;
        };

        options.Events.OnTicketReceived = async ticket =>
        {
            ticket.HandleResponse();
            var success = await CompleteGoogleAsync(ticket);
            ticket.Response.Redirect(success ? "/" : FailurePath);
        };

        options.Events.OnRemoteFailure = failure =>
        {
            failure.HandleResponse();
            failure.Response.Redirect(FailurePath);
            return Task.CompletedTask;
        };
    }

    private static async Task<IResult> BeginGoogleAsync(
        HttpContext context, CurrentMember current, IConfiguration config, CancellationToken token)
    {
        if (!Enabled(config))
            return Results.Redirect(FailurePath);

        var session = await current.ReadSessionAsync(context, token);
        var properties = new AuthenticationProperties { RedirectUri = "/" };
        if (session is not null)
            properties.Items["linkSession"] = session.Version.ToString();

        return Results.Challenge(properties, [GoogleDefaults.AuthenticationScheme]);
    }

    private static async Task<bool> CompleteGoogleAsync(TicketReceivedContext ticket)
    {
        var profile = ticket.Principal;
        var subject = profile?.FindFirstValue(ClaimTypes.NameIdentifier);
        var email = profile?.FindFirstValue(ClaimTypes.Email);
        if (profile is null || !profile.HasClaim("verified_email", "true") ||
            string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(email))
            return false;

        var context = ticket.HttpContext;
        var db = context.RequestServices.GetRequiredService<DbContext>();
        var token = context.RequestAborted;
        var current = context.RequestServices.GetRequiredService<CurrentMember>();
        var session = await current.ReadSessionAsync(context, token);
        ticket.Properties!.Items.TryGetValue("linkSession", out var challengeSession);
        if (challengeSession != session?.Version.ToString())
            return false;

        if (session is { Member.Linked: false })
            return await LinkAsync(context, db, session, subject, token);

        var config = context.RequestServices.GetRequiredService<IConfiguration>();
        if (session is null && string.Equals(config["Family:OwnerEmail"]?.Trim(), email, StringComparison.OrdinalIgnoreCase))
        {
            var name = profile.FindFirstValue(ClaimTypes.Name)?.Trim();
            await BootstrapAsync(db, config["Family:Name"], name, subject, token);
        }

        var member = await db.Set<MemberRow>()
            .Where(m => m.GoogleSubject == subject && m.RemovalId == null)
            .Select(m => new { m.Id, m.FamilyId, m.SessionVersion })
            .SingleOrDefaultAsync(token);
        if (member is null || (session is not null && member.Id != session.Member.Id))
            return false;

        await CurrentMember.SignInAsync(context, member.Id, member.FamilyId, member.SessionVersion, subject);
        return true;
    }

    private static async Task<bool> LinkAsync(
        HttpContext context, DbContext db, Session session, string subject, CancellationToken token)
    {
        var member = session.Member;
        var version = Guid.NewGuid();
        try
        {
            var linked = await db.Set<MemberRow>()
                .Where(m => m.Id == member.Id && m.FamilyId == member.FamilyId && m.SessionVersion == session.Version
                    && m.GoogleSubject == null && m.Role == "contributor" && m.RemovalId == null)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(m => m.GoogleSubject, subject)
                    .SetProperty(m => m.SessionVersion, version), token);
            if (linked != 1)
                return false;
        }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return false;
        }

        await CurrentMember.SignInAsync(context, member.Id, member.FamilyId, version, subject);
        return true;
    }

    private static async Task BootstrapAsync(
        DbContext db, string? family, string? name, string subject, CancellationToken token)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
            if (await FamilyModule.HasFamiliesAsync(db, token))
                return;

            var book = new FamilyRow
            {
                Id = Guid.NewGuid(),
                Name = string.IsNullOrWhiteSpace(family) ? "Our Family" : family.Trim()
            };
            db.Add(book);
            db.Add(new MemberRow
            {
                FamilyId = book.Id,
                Name = name is { Length: > 0 and <= 200 } ? name : "Organizer",
                Role = "owner",
                GoogleSubject = subject
            });
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }
        catch (Exception error) when (error.GetBaseException() is PostgresException
            { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            if (!await FamilyModule.HasFamiliesAsync(db, token))
                throw;
        }
    }
}
