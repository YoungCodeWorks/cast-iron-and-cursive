using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Family;

internal static class AcceptInvitation
{
    private sealed record AcceptRequest(string? Token);

    public static void Map(RouteGroupBuilder api) =>
        api.MapPost("/accept", AcceptAsync)
            .WithName("AcceptInvitation")
            .Produces<Member>().Produces<InvitationError>(400).Produces(403).Produces<InvitationError>(409).Produces(415);

    private static async Task<IResult> AcceptAsync(
        AcceptRequest request, HttpContext context, ICurrentMember current, DbContext db, CancellationToken token)
    {
        if (await current.GetAsync(context, token) is not null)
            return Results.Conflict(new InvitationError("Sign out before using this invitation."));
        if (request.Token is not { Length: 43 } secret)
            return Invalid();

        var hash = Invitation.Hash(secret);
        var invitation = db.Set<MemberRow>()
            .Where(m => m.InviteHash == hash && m.InviteExpiresAt > DateTimeOffset.UtcNow
                && m.Role == "contributor" && m.GoogleSubject == null && m.RemovalId == null);
        var member = await invitation
            .Select(m => new Member(m.Id, m.FamilyId, m.Name, m.Role, false))
            .SingleOrDefaultAsync(token);
        if (member is null)
            return Invalid();

        var version = Guid.NewGuid();
        var claimed = await invitation.ExecuteUpdateAsync(setters => setters
            .SetProperty(m => m.InviteHash, (byte[]?)null)
            .SetProperty(m => m.InviteExpiresAt, (DateTimeOffset?)null)
            .SetProperty(m => m.SessionVersion, version), token);
        if (claimed != 1)
            return Invalid();

        await CurrentMember.SignInAsync(context, member.Id, member.FamilyId, version, null);
        return Results.Ok(member);
    }

    private static IResult Invalid() =>
        Results.BadRequest(new InvitationError("This invitation is no longer valid. Ask the organizer for another link."));
}
