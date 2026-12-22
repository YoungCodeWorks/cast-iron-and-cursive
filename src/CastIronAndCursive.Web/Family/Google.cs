using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Npgsql;

namespace CastIronAndCursive.Web;

public static partial class FamilyAccess
{
    private const string FailurePath = "/?auth=failed";

    private static bool GoogleEnabled(IConfiguration configuration) =>
        !string.IsNullOrWhiteSpace(configuration["Authentication:Google:ClientId"]) &&
        !string.IsNullOrWhiteSpace(configuration["Authentication:Google:ClientSecret"]);

    private static void ConfigureGoogle(GoogleOptions options, WebApplicationBuilder builder)
    {
        var settings = builder.Configuration.GetSection("Authentication:Google");
        options.ClientId = settings["ClientId"]!;
        options.ClientSecret = settings["ClientSecret"]!;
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
        HttpContext context, NpgsqlDataSource db, IConfiguration config, CancellationToken token)
    {
        if (!GoogleEnabled(config))
            return Results.Redirect(FailurePath);

        var session = await ReadSessionAsync(context, db, token);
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
        var db = context.RequestServices.GetRequiredService<NpgsqlDataSource>();
        var token = context.RequestAborted;
        var session = await ReadSessionAsync(context, db, token);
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

        await using var cmd = db.CreateCommand("""
            SELECT id, family_id, session_version FROM members WHERE google_subject = $1
            """);
        cmd.Parameters.AddWithValue(subject);
        await using var row = await cmd.ExecuteReaderAsync(token);
        if (!await row.ReadAsync(token) || (session is not null && row.GetGuid(0) != session.Member.Id))
            return false;

        await SignInAsync(context, row.GetGuid(0), row.GetGuid(1), row.GetGuid(2), subject);
        return true;
    }

    private static async Task<bool> LinkAsync(
        HttpContext context, NpgsqlDataSource db, Session session, string subject, CancellationToken token)
    {
        await using var cmd = db.CreateCommand("""
            UPDATE members SET google_subject = $1, session_version = gen_random_uuid()
            WHERE id = $2 AND family_id = $3 AND session_version = $4
                AND google_subject IS NULL AND role = 'contributor'
            RETURNING session_version
            """);
        cmd.Parameters.AddWithValue(subject);
        cmd.Parameters.AddWithValue(session.Member.Id);
        cmd.Parameters.AddWithValue(session.Member.FamilyId);
        cmd.Parameters.AddWithValue(session.Version);
        try
        {
            if (await cmd.ExecuteScalarAsync(token) is not Guid version)
                return false;
            await SignInAsync(context, session.Member.Id, session.Member.FamilyId, version, subject);
            return true;
        }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return false;
        }
    }

    private static async Task BootstrapAsync(
        NpgsqlDataSource db, string? family, string? name, string subject, CancellationToken token)
    {
        await using var connection = await db.OpenConnectionAsync(token);
        await using var transaction = await connection.BeginTransactionAsync(token);
        await using var gate = new NpgsqlCommand("LOCK TABLE families IN SHARE ROW EXCLUSIVE MODE", connection, transaction);
        await gate.ExecuteNonQueryAsync(token);

        await using var cmd = new NpgsqlCommand("""
            WITH first_family AS (
                INSERT INTO families (name)
                SELECT $1 WHERE NOT EXISTS (SELECT 1 FROM families)
                RETURNING id
            )
            INSERT INTO members (family_id, name, role, google_subject)
            SELECT id, $2, 'owner', $3 FROM first_family
            """, connection, transaction);
        cmd.Parameters.AddWithValue(string.IsNullOrWhiteSpace(family) ? "Our Family" : family.Trim());
        cmd.Parameters.AddWithValue(name is { Length: > 0 and <= 200 } ? name : "Organizer");
        cmd.Parameters.AddWithValue(subject);
        await cmd.ExecuteNonQueryAsync(token);
        await transaction.CommitAsync(token);
    }
}
