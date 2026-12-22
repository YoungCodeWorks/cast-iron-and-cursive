using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Family;

public sealed record MemberName
{
    public required Guid Id { get; init; }
    public required string Name { get; init; }
}

public static class MemberQueries
{
    public static IQueryable<MemberName> NamesForFamily(DbContext db, Guid familyId) =>
        db.Set<MemberRow>().Where(m => m.FamilyId == familyId)
            .Select(m => new MemberName { Id = m.Id, Name = m.Name });
}
