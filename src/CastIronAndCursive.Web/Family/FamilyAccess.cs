using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Npgsql;

namespace CastIronAndCursive.Web;

public sealed record Member(Guid Id, Guid FamilyId, string Name, string Role, bool Linked)
{
    public bool CanReview => Role is "owner" or "organizer";
}

public static partial class FamilyAccess
{
    private const string Cookies = CookieAuthenticationDefaults.AuthenticationScheme;

    public static void AddFamilyAccess(this WebApplicationBuilder builder, bool preview)
    {
        var auth = builder.Services.AddAuthentication(Cookies).AddCookie(options =>
        {
            options.Cookie.Name = preview ? "CastIronAndCursive.Preview" : "CastIronAndCursive.Session";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
                ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            options.ExpireTimeSpan = TimeSpan.FromDays(30);
            options.SlidingExpiration = true;
        });

        if (GoogleEnabled(builder.Configuration))
            auth.AddGoogle(options => ConfigureGoogle(options, builder));
    }

    public static void MapFamilyAccess(this WebApplication app, bool preview)
    {
        var googleEnabled = GoogleEnabled(app.Configuration);
        if (preview)
            app.MapPost("/api/preview/{role}", EnterPreviewAsync);

        app.MapGet("/api/me", async (HttpContext context, NpgsqlDataSource db, CancellationToken token) =>
        {
            var session = await ReadSessionAsync(context, db, token);
            return Results.Ok(new { member = session?.Member, familyName = session?.FamilyName, googleEnabled, preview });
        });

        app.MapPost("/api/logout", async (HttpContext context) =>
        {
            await context.SignOutAsync(Cookies);
            return Results.NoContent();
        });

        app.MapGet("/auth/google", BeginGoogleAsync);
        app.MapPost("/api/accept", AcceptAsync);

        var organizers = app.MapGroup("/api").AddEndpointFilter(async (invocation, next) =>
        {
            var context = invocation.HttpContext;
            var db = context.RequestServices.GetRequiredService<NpgsqlDataSource>();
            var member = await CurrentAsync(context, db, context.RequestAborted);
            if (member is null)
                return Results.Unauthorized();
            if (!member.CanReview)
                return Results.StatusCode(StatusCodes.Status403Forbidden);

            context.Items[typeof(Member)] = member;
            return await next(invocation);
        });

        organizers.MapGet("/members", MembersAsync);
        organizers.MapPost("/invites", InviteAsync);
        organizers.MapPost("/members/{id:guid}/invite", ReplaceAsync);
        organizers.MapDelete("/members/{id:guid}/invite", RevokeAsync);
    }

    public static async Task<Member?> CurrentAsync(
        HttpContext context, NpgsqlDataSource db, CancellationToken token) =>
        (await ReadSessionAsync(context, db, token))?.Member;

    private sealed record Session(Member Member, string FamilyName, Guid Version);

    private static async Task<Session?> ReadSessionAsync(
        HttpContext context, NpgsqlDataSource db, CancellationToken token)
    {
        var user = (await context.AuthenticateAsync(Cookies)).Principal;
        if (!Guid.TryParse(user?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
            !Guid.TryParse(user.FindFirstValue("family"), out var familyId) ||
            !Guid.TryParse(user.FindFirstValue("version"), out var version))
            return null;

        await using var cmd = db.CreateCommand("""
            SELECT m.id, m.family_id, m.name, m.role, m.google_subject, f.name
            FROM members m JOIN families f ON m.family_id = f.id
            WHERE m.id = $1 AND m.family_id = $2 AND m.session_version = $3
            """);
        cmd.Parameters.AddWithValue(id);
        cmd.Parameters.AddWithValue(familyId);
        cmd.Parameters.AddWithValue(version);
        await using var row = await cmd.ExecuteReaderAsync(token);
        if (!await row.ReadAsync(token))
            return null;

        var member = ReadMember(row);
        var verifiedSubject = user.FindFirstValue("google");
        if (member.Linked && row.GetString(4) != verifiedSubject)
            return null;
        if (!member.Linked && (member.CanReview || verifiedSubject is not null))
            return null;

        return new Session(member, row.GetString(5), version);
    }

    private static Member ReadMember(NpgsqlDataReader row) =>
        new(row.GetGuid(0), row.GetGuid(1), row.GetString(2), row.GetString(3), !row.IsDBNull(4));

    private static Task SignInAsync(HttpContext context, Guid id, Guid familyId, Guid version, string? subject)
    {
        var identity = new ClaimsIdentity(Cookies);
        identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, id.ToString()));
        identity.AddClaim(new Claim("family", familyId.ToString()));
        identity.AddClaim(new Claim("version", version.ToString()));
        if (subject is not null)
            identity.AddClaim(new Claim("google", subject));

        return context.SignInAsync(Cookies, new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = true });
    }
}
