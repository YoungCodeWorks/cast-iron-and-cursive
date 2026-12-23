using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Family;

internal static class IssueInvitation
{
    private sealed record InviteRequest(string? Name);

    public static void Map(RouteGroupBuilder organizers)
    {
        organizers.MapPost("/invites", InviteAsync)
            .WithName("IssueInvitation")
            .Produces<Invitation>().Produces<InvitationError>(400).Produces(401).Produces(403).Produces(415);
        organizers.MapPost("/members/{id:guid}/invite", ReplaceAsync)
            .WithName("ReplaceInvitation")
            .Produces<Invitation>().Produces(401).Produces(403).Produces(404);
    }

    private static async Task<IResult> InviteAsync(
        InviteRequest request, HttpContext context, DbContext db, CancellationToken token)
    {
        var name = request.Name?.Trim();
        if (name is not { Length: > 0 and <= 100 } || name.Any(char.IsControl))
            return Results.BadRequest(new InvitationError("Enter a name of 1 to 100 characters."));

        var secret = Invitation.CreateToken();
        var member = new MemberRow
        {
            FamilyId = Organizer.FamilyId(context),
            Name = name,
            Role = "contributor",
            InviteHash = Invitation.Hash(secret),
            InviteExpiresAt = Invitation.ExpiresAt()
        };
        db.Add(member);
        await db.SaveChangesAsync(token);
        return Results.Ok(new Invitation(secret, member.Id));
    }

    private static async Task<IResult> ReplaceAsync(
        Guid id, HttpContext context, DbContext db, CancellationToken token)
    {
        var familyId = Organizer.FamilyId(context);
        var secret = Invitation.CreateToken();
        var replaced = await db.Set<MemberRow>()
            .Where(m => m.FamilyId == familyId && m.Id == id && m.Role == "contributor"
                && m.RemovalId == null && m.GoogleSubject == null && m.DescopeSubject == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(m => m.InvitationCancelled, false)
                .SetProperty(m => m.InviteHash, Invitation.Hash(secret))
                .SetProperty(m => m.InviteExpiresAt, Invitation.ExpiresAt())
                .SetProperty(m => m.SessionVersion, Guid.NewGuid()), token);
        return replaced == 1 ? Results.Ok(new Invitation(secret, id)) : Results.NotFound();
    }
}
