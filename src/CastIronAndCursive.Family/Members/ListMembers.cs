using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Family;

internal static class ListMembers
{
    private sealed record DirectoryMember(Guid Id, Guid FamilyId, string Name,
        [property: AllowedValues("owner", "organizer", "contributor")] string Role, bool Linked, bool CanReview,
        [property: AllowedValues("active", "pending", "expired", "cancelled", "removed")] string Access, Guid? RemovalId,
        bool EmailLinked);

    public static void Map(RouteGroupBuilder organizers) =>
        organizers.MapGet("/members", MembersAsync)
            .WithName("ListMembers")
            .Produces<DirectoryMember[]>().Produces(401).Produces(403);

    private static async Task<IResult> MembersAsync(
        HttpContext context, DbContext db, CancellationToken token)
    {
        var familyId = Organizer.FamilyId(context);
        var members = await db.Set<MemberRow>()
            .Where(m => m.FamilyId == familyId)
            .OrderBy(m => m.Name).ThenBy(m => m.Id)
            .Select(m => new DirectoryMember(m.Id, m.FamilyId, m.Name, m.Role, m.DescopeSubject != null,
                m.Role == "owner" || m.Role == "organizer",
                m.RemovalId != null ? "removed" : m.InvitationCancelled ? "cancelled" :
                m.InviteExpiresAt == null ? "active" : m.InviteExpiresAt > DateTimeOffset.UtcNow ? "pending" : "expired",
                m.RemovalId, m.DescopeSubject != null && m.DescopeIssuer != FamilyModule.SampleIssuer))
            .ToArrayAsync(token);
        return Results.Ok(members);
    }
}
