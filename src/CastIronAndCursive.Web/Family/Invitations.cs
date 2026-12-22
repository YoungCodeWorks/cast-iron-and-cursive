using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Npgsql;

namespace CastIronAndCursive.Web;

public static partial class FamilyAccess
{
    private sealed record InviteRequest(string? Name);
    private sealed record AcceptRequest(string? Token);

    private static Guid OrganizerFamily(HttpContext context) =>
        ((Member)context.Items[typeof(Member)]!).FamilyId;

    private static async Task<IResult> MembersAsync(
        HttpContext context, NpgsqlDataSource db, CancellationToken token)
    {
        await using var cmd = db.CreateCommand("""
            SELECT id, family_id, name, role, google_subject FROM members
            WHERE family_id = $1 ORDER BY name, id
            """);
        cmd.Parameters.AddWithValue(OrganizerFamily(context));
        await using var rows = await cmd.ExecuteReaderAsync(token);
        var members = new List<Member>();
        while (await rows.ReadAsync(token))
            members.Add(ReadMember(rows));
        return Results.Ok(members);
    }

    private static Task<IResult> InviteAsync(
        InviteRequest request, HttpContext context, NpgsqlDataSource db, CancellationToken token)
    {
        var name = request.Name?.Trim();
        if (name is not { Length: > 0 and <= 100 } || name.Any(char.IsControl))
            return Task.FromResult<IResult>(Results.BadRequest(new { error = "Enter a name of 1 to 100 characters." }));

        return IssueAsync(db, OrganizerFamily(context), null, name, token);
    }

    private static Task<IResult> ReplaceAsync(
        Guid id, HttpContext context, NpgsqlDataSource db, CancellationToken token) =>
        IssueAsync(db, OrganizerFamily(context), id, null, token);

    private static async Task<IResult> IssueAsync(
        NpgsqlDataSource db, Guid familyId, Guid? memberId, string? name, CancellationToken token)
    {
        var secret = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        await using var cmd = db.CreateCommand(memberId.HasValue ? """
            UPDATE members
            SET invite_hash = $1, invite_expires_at = now() + interval '7 days',
                session_version = gen_random_uuid()
            WHERE family_id = $2 AND id = $3 AND role = 'contributor' AND google_subject IS NULL
            RETURNING id
            """ : """
            INSERT INTO members (invite_hash, invite_expires_at, family_id, name, role)
            VALUES ($1, now() + interval '7 days', $2, $3, 'contributor')
            RETURNING id
            """);
        cmd.Parameters.AddWithValue(HashInvite(secret));
        cmd.Parameters.AddWithValue(familyId);
        if (memberId.HasValue)
            cmd.Parameters.AddWithValue(memberId.Value);
        else
            cmd.Parameters.AddWithValue(name!);

        return await cmd.ExecuteScalarAsync(token) is Guid id
            ? Results.Ok(new { token = secret, memberId = id })
            : Results.NotFound();
    }

    private static async Task<IResult> RevokeAsync(
        Guid id, HttpContext context, NpgsqlDataSource db, CancellationToken token)
    {
        await using var cmd = db.CreateCommand("""
            UPDATE members SET invite_hash = NULL, invite_expires_at = NULL
            WHERE family_id = $1 AND id = $2 AND role = 'contributor' AND google_subject IS NULL
            """);
        cmd.Parameters.AddWithValue(OrganizerFamily(context));
        cmd.Parameters.AddWithValue(id);
        return await cmd.ExecuteNonQueryAsync(token) == 1 ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> AcceptAsync(
        AcceptRequest request, HttpContext context, NpgsqlDataSource db, CancellationToken token)
    {
        if (await CurrentAsync(context, db, token) is not null)
            return Results.Conflict(new { error = "Sign out before using this invitation." });
        if (request.Token is not { Length: 43 } secret)
            return Results.BadRequest(new { error = "This invitation is no longer valid. Ask the organizer for another link." });

        await using var cmd = db.CreateCommand("""
            UPDATE members SET invite_hash = NULL, invite_expires_at = NULL,
                               session_version = gen_random_uuid()
            WHERE invite_hash = $1 AND invite_expires_at > now()
                AND role = 'contributor' AND google_subject IS NULL
            RETURNING id, family_id, name, role, google_subject, session_version
            """);
        cmd.Parameters.AddWithValue(HashInvite(secret));
        await using var row = await cmd.ExecuteReaderAsync(token);
        if (!await row.ReadAsync(token))
            return Results.BadRequest(new { error = "This invitation is no longer valid. Ask the organizer for another link." });

        var member = ReadMember(row);
        await SignInAsync(context, member.Id, member.FamilyId, row.GetGuid(5), null);
        return Results.Ok(member);
    }

    private static byte[] HashInvite(string secret) =>
        SHA256.HashData(Encoding.ASCII.GetBytes(secret));
}
