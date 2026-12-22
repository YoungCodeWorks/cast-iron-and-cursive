using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Family;

internal static class ListMembers
{
    public static void Map(RouteGroupBuilder organizers) =>
        organizers.MapGet("/members", MembersAsync)
            .WithName("ListMembers")
            .Produces<Member[]>().Produces(401).Produces(403);

    private static async Task<IResult> MembersAsync(
        HttpContext context, DbContext db, CancellationToken token)
    {
        var familyId = Organizer.FamilyId(context);
        var members = await db.Set<MemberRow>()
            .Where(m => m.FamilyId == familyId)
            .OrderBy(m => m.Name).ThenBy(m => m.Id)
            .Select(m => new Member(m.Id, m.FamilyId, m.Name, m.Role, m.GoogleSubject != null))
            .ToArrayAsync(token);
        return Results.Ok(members);
    }
}
