using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Family;

internal static class RevokeInvitation
{
    public static void Map(RouteGroupBuilder organizers) =>
        organizers.MapDelete("/members/{id:guid}/invite", RevokeAsync)
            .WithName("RevokeInvitation")
            .Produces(204).Produces(401).Produces(403).Produces(404);

    private static async Task<IResult> RevokeAsync(
        Guid id, HttpContext context, DbContext db, CancellationToken token)
    {
        var familyId = Organizer.FamilyId(context);
        var revoked = await db.Set<MemberRow>()
            .Where(m => m.FamilyId == familyId && m.Id == id && m.Role == "contributor"
                && m.RemovalId == null && m.GoogleSubject == null && m.DescopeSubject == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(m => m.InvitationCancelled, m => m.InvitationCancelled || m.InviteHash != null)
                .SetProperty(m => m.InviteHash, (byte[]?)null)
                .SetProperty(m => m.InviteExpiresAt, (DateTimeOffset?)null), token);
        return revoked == 1 ? Results.NoContent() : Results.NotFound();
    }
}
