using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Npgsql;

namespace CastIronAndCursive.Family;

internal static class DescopeSignIn
{
    private const string Scheme = "Descope";
    private const string Pending = "DescopeConfirmation";
    private const string Failed = "/?auth=email-failed";
    private const string Version = "guestVersion";
    private sealed record ConfirmRequest(Guid Id);
    internal sealed record Link(EmailConfirmation Confirmation, string Subject);

    public static void Map(WebApplication app, RouteGroupBuilder api)
    {
        app.MapGet("/auth/descope", BeginAsync).WithTags("Family")
            .WithName("BeginDescopeSignIn")
            .WithSummary("Start hosted sign-in or email verification for an invited contributor.")
            .Produces(302).Produces(404);
        api.MapPost("/me/email", ConfirmAsync).WithName("ConfirmPreviewEmail")
            .WithSummary("Connect the verified identity to the current invited contributor.")
            .Produces(204).Produces(400).Produces(401).Produces(403).Produces(404).Produces(409).Produces(415);
        api.MapDelete("/me/email", CancelAsync).WithName("CancelPreviewEmail")
            .WithSummary("Discard pending email verification for this browser.")
            .Produces(204).Produces(403).Produces(404);
    }

    public static void Configure(AuthenticationBuilder auth, WebApplicationBuilder builder, bool preview, bool export)
    {
        var development = builder.Environment.IsDevelopment();
        var settings = export ? new DescopeSettings(false) : DescopeSettings.Read(builder.Configuration, preview, development);
        builder.Services.AddSingleton(settings);
        if (settings.Issuer is not { } issuer)
            return;

        var section = builder.Configuration.GetSection("Authentication:Descope");
        var secure = development && settings.PublicOrigin is null
            ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        auth.AddCookie(Pending, options =>
        {
            options.Cookie.Name = FamilyModule.SessionCookie(preview) + ".Link";
            options.Cookie.SecurePolicy = secure;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
            options.SlidingExpiration = false;
        });
        auth.AddOpenIdConnect(Scheme, options =>
        {
            options.Authority = issuer;
            options.RequireHttpsMetadata = new Uri(issuer).Scheme == "https";
            options.ClientId = section["ClientId"];
            options.ClientSecret = section["ClientSecret"];
            options.CallbackPath = "/auth/descope/callback";
            options.ResponseType = OpenIdConnectResponseType.Code;
            options.ResponseMode = OpenIdConnectResponseMode.Query;
            options.UsePkce = true;
            options.MapInboundClaims = false;
            options.Scope.Clear();
            options.Scope.Add("openid");
            options.Scope.Add("email");
            options.Prompt = "login";
            options.CorrelationCookie.SameSite = SameSiteMode.Lax;
            options.CorrelationCookie.SecurePolicy = secure;
            options.NonceCookie.SameSite = SameSiteMode.Lax;
            options.NonceCookie.SecurePolicy = secure;
            options.Events.OnTokenValidated = ticket =>
            {
                if (ticket.SecurityToken.Issuer != issuer)
                    ticket.Fail("Unexpected Descope issuer.");
                return Task.CompletedTask;
            };
            options.Events.OnTicketReceived = async ticket =>
            {
                ticket.HandleResponse();
                ticket.Response.Redirect(await CompleteAsync(ticket, issuer, preview));
            };
            options.Events.OnRemoteFailure = failure =>
            {
                failure.HandleResponse();
                failure.Response.Redirect(Failed);
                return Task.CompletedTask;
            };
        });
    }

    public static void UsePublicOrigin(WebApplication app)
    {
        if (app.Services.GetRequiredService<DescopeSettings>().PublicOrigin is not { } origin)
            return;

        var host = new HostString(origin.Authority);
        app.Use((context, next) =>
        {
            if (context.Request.Path.StartsWithSegments("/auth/descope"))
            {
                context.Request.Scheme = origin.Scheme;
                context.Request.Host = host;
            }
            return next();
        });
    }

    private static async Task<IResult> BeginAsync(HttpContext context, CurrentMember current,
        DescopeSettings settings, CancellationToken token)
    {
        if (!settings.Enabled)
            return Results.NotFound();
        var session = await current.ReadSessionAsync(context, token);
        if (session is not null && session.Member is not { Role: "contributor", Linked: false })
            return Results.Redirect(Failed);

        await ClearAsync(context);
        var properties = new AuthenticationProperties { RedirectUri = "/" };
        if (session is not null)
            properties.Items[Version] = session.Version.ToString();
        return Results.Challenge(properties, [Scheme]);
    }

    private static async Task<string> CompleteAsync(TicketReceivedContext ticket, string issuer, bool preview)
    {
        var user = ticket.Principal;
        if (user?.FindFirstValue("sub") is not { Length: > 0 and <= 255 } subject ||
            user.FindFirstValue("email") is not { Length: > 0 and <= 320 } email ||
            !bool.TryParse(user.FindFirstValue("email_verified"), out var verified) || !verified)
            return Failed;

        var context = ticket.HttpContext;
        var token = context.RequestAborted;
        var current = context.RequestServices.GetRequiredService<CurrentMember>();
        var session = await current.ReadSessionAsync(context, token);
        ticket.Properties!.Items.TryGetValue(Version, out var version);
        if (version != session?.Version.ToString())
            return Failed;

        var db = context.RequestServices.GetRequiredService<DbContext>();
        if (preview && email.Equals("sam@example.test", StringComparison.OrdinalIgnoreCase))
        {
            if (session is not null || !await DescopeMemberships.BindSampleOrganizerAsync(db, issuer, subject, token))
                return Failed;
        }

        if (!preview && session is null)
        {
            var config = context.RequestServices.GetRequiredService<IConfiguration>();
            if (email.Equals(config["Family:OwnerEmail"]?.Trim(), StringComparison.OrdinalIgnoreCase))
                await DescopeMemberships.BootstrapOwnerAsync(db, config["Family:Name"], config["Family:OwnerName"],
                    issuer, subject, token);
        }

        if (session is not null)
        {
            if (session.Member is not { Role: "contributor", Linked: false })
                return Failed;
            var identity = new ClaimsIdentity(Pending);
            identity.AddClaim(new Claim(Version, session.Version.ToString()));
            identity.AddClaim(new Claim("issuer", issuer));
            identity.AddClaim(new Claim("sub", subject));
            identity.AddClaim(new Claim("email", email));
            identity.AddClaim(new Claim("confirmation", Guid.NewGuid().ToString()));
            await context.SignInAsync(Pending, new ClaimsPrincipal(identity));
            return "/";
        }

        var memberships = await DescopeMemberships.Active(db, issuer, subject)
            .OrderBy(m => m.Role == "contributor").ThenBy(m => m.Id)
            .Select(m => new { m.Id, m.FamilyId, m.SessionVersion }).Take(2).ToArrayAsync(token);
        if (memberships.Length == 0)
            return Failed;
        var member = memberships[0];
        await CurrentMember.SignInAsync(context, member.Id, member.FamilyId, member.SessionVersion, subject, issuer);
        return memberships.Length > 1 ? "/?choose=cookbook" : "/";
    }

    public static Task ClearAsync(HttpContext context) => context.SignOutAsync(Pending);

    public static async Task<Link?> PendingAsync(HttpContext context, Session? session, DescopeSettings settings)
    {
        if (!settings.Enabled || session?.Member is not { Role: "contributor", Linked: false })
            return null;
        var pending = (await context.AuthenticateAsync(Pending)).Principal;
        if (pending?.FindFirstValue(Version) != session.Version.ToString() ||
            pending.FindFirstValue("issuer") != settings.Issuer ||
            !Guid.TryParse(pending.FindFirstValue("confirmation"), out var id))
            return null;
        return new Link(new EmailConfirmation(id, pending.FindFirstValue("email")!), pending.FindFirstValue("sub")!);
    }

    private static async Task<IResult> CancelAsync(HttpContext context, DescopeSettings settings)
    {
        if (!settings.Enabled)
            return Results.NotFound();
        await ClearAsync(context);
        return Results.NoContent();
    }

    private static async Task<IResult> ConfirmAsync(ConfirmRequest request, HttpContext context,
        DescopeSettings settings, CurrentMember current, DbContext db, CancellationToken token)
    {
        if (!settings.Enabled)
            return Results.NotFound();
        var session = await current.ReadSessionAsync(context, token);
        if (session is null)
            return Results.Unauthorized();
        var link = await PendingAsync(context, session, settings);
        if (link is null || link.Confirmation.Id != request.Id)
            return Results.Conflict();

        await ClearAsync(context);
        var member = session.Member;
        var version = Guid.NewGuid();
        try
        {
            var linked = await db.Set<MemberRow>()
                .Where(m => m.Id == member.Id && m.FamilyId == member.FamilyId && m.SessionVersion == session.Version
                    && m.Role == "contributor" && m.RemovalId == null && m.DescopeSubject == null)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(m => m.DescopeIssuer, settings.Issuer)
                    .SetProperty(m => m.DescopeSubject, link.Subject)
                    .SetProperty(m => m.SessionVersion, version), token);
            if (linked != 1)
                return Results.Conflict();
        }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return Results.Conflict();
        }

        await CurrentMember.SignInAsync(context, member.Id, member.FamilyId, version, link.Subject, settings.Issuer);
        return Results.NoContent();
    }
}
