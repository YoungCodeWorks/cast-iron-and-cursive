using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Family;

internal static class ContributorAccess
{
    private sealed record RestoreRequest(Guid RemovalId, bool IdentityVerified);

    public static void Map(RouteGroupBuilder organizers)
    {
        organizers.MapDelete("/members/{id:guid}/access", RemoveAsync)
            .WithName("RemoveContributorAccess")
            .WithSummary("Owners and organizers can end a contributor's access on all devices without deleting their work.")
            .Produces(204).Produces(401).Produces(403).Produces(404);
        organizers.MapPost("/members/{id:guid}/restore", RestoreAsync)
            .WithName("RestoreContributorAccess")
            .WithSummary("After private verification an owner or organizer can issue a new invitation for this removal.")
            .Produces<Invitation>().Produces<InvitationError>(400).Produces(401).Produces(403).Produces(404).Produces(415);
    }

    private static IQueryable<MemberRow> Contributor(DbContext db, HttpContext context, Guid id)
    {
        var familyId = Organizer.FamilyId(context);
        return db.Set<MemberRow>().Where(m => m.Id == id && m.FamilyId == familyId && m.Role == "contributor");
    }

    private static async Task<IResult> RemoveAsync(
        Guid id, HttpContext context, DbContext db, CancellationToken token)
    {
        var removed = await Contributor(db, context, id)
            .Where(m => m.RemovalId == null)
            .ExecuteUpdateAsync(update => update
                .SetProperty(m => m.RemovalId, Guid.NewGuid())
                .SetProperty(m => m.GoogleSubject, (string?)null)
                .SetProperty(m => m.DescopeIssuer, (string?)null)
                .SetProperty(m => m.DescopeSubject, (string?)null)
                .SetProperty(m => m.SessionVersion, Guid.NewGuid())
                .SetProperty(m => m.InviteHash, (byte[]?)null)
                .SetProperty(m => m.InviteExpiresAt, (DateTimeOffset?)null), token);
        return removed == 1 ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> RestoreAsync(
        Guid id, RestoreRequest request, HttpContext context, DbContext db, CancellationToken token)
    {
        if (!request.IdentityVerified || request.RemovalId == Guid.Empty)
            return Results.BadRequest(new InvitationError("Verify the contributor privately before inviting them back."));

        var secret = Invitation.CreateToken();
        var restored = await Contributor(db, context, id)
            .Where(m => m.RemovalId == request.RemovalId)
            .ExecuteUpdateAsync(update => update
                .SetProperty(m => m.RemovalId, (Guid?)null)
                .SetProperty(m => m.InvitationCancelled, false)
                .SetProperty(m => m.SessionVersion, Guid.NewGuid())
                .SetProperty(m => m.InviteHash, Invitation.Hash(secret))
                .SetProperty(m => m.InviteExpiresAt, Invitation.ExpiresAt()), token);
        return restored == 1 ? Results.Ok(new Invitation(secret, id)) : Results.NotFound();
    }
}
