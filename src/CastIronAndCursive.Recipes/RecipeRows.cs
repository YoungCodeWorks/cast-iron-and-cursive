using CastIronAndCursive.Family;
using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Recipes;

internal static class RecipeRows
{
    internal static Task<RecipeRevision?> LatestSubmissionAsync(DbContext db, Member member, Guid id, CancellationToken token) =>
        db.Set<RecipeRevision>().AsNoTracking().Include(r => r.Photos)
            .Where(r => r.FamilyId == member.FamilyId && r.RecipeId == id && r.SubmitterId == member.Id)
            .OrderByDescending(r => r.Version).FirstOrDefaultAsync(token);

    internal static Recipe Read(RecipeRevision row, string submitter) =>
        new(row.RecipeId, row.Version, submitter, row.Status, row.Reason, row.Title, row.Author,
            row.Section, row.Ingredients, row.Directions, row.Yield, row.Temperature, row.Timing, row.Story,
            row.Photos.OrderBy(p => p.Position).Select(p => new RecipePhoto(p.PhotoId, p.Kind, p.Caption)).ToArray());

    internal sealed class VisibleRevision
    {
        public required RecipeRevision Revision { get; init; }
        public bool Published { get; init; }
        public bool Editable { get; init; }
    }

    internal static IQueryable<VisibleRevision> Visible(DbContext db, Member member)
    {
        var family = db.Set<RecipeRevision>().AsNoTracking().Where(r => r.FamilyId == member.FamilyId);
        return from r in family.Include(r => r.Photos)
               let published = r.Status == "approved" && !family.Any(newer =>
                   newer.RecipeId == r.RecipeId && newer.Version > r.Version && newer.Status == "approved")
               let editable = (r.SubmitterId == member.Id || (member.CanReview && r.Status == "pending"))
                   && !family.Any(newer => newer.RecipeId == r.RecipeId && newer.Version > r.Version)
               where published || editable
               select new VisibleRevision { Revision = r, Published = published, Editable = editable };
    }

    internal static async Task<(Guid SubmitterId, Recipe? Recipe)> LatestAsync(
        DbContext db, Guid family, Guid id, bool approvedOnly, CancellationToken token)
    {
        var query =
            from revision in db.Set<RecipeRevision>().AsNoTracking().Include(r => r.Photos)
            where revision.FamilyId == family && revision.RecipeId == id
            where !approvedOnly || revision.Status == "approved"
            join member in MemberQueries.NamesForFamily(db, family) on revision.SubmitterId equals member.Id
            orderby revision.Version descending
            select new { Revision = revision, member.Name };
        var row = await query.FirstOrDefaultAsync(token);
        return row is null ? default : (row.Revision.SubmitterId, Read(row.Revision, row.Name));
    }
}
