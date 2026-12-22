using CastIronAndCursive.Family;
using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Recipes;

internal static class RecipeRows
{
    internal static Recipe Read(RecipeRevision row, string submitter) =>
        new(row.RecipeId, row.Version, submitter, row.Status, row.Reason, row.Title, row.Author,
            row.Section, row.Ingredients, row.Directions, row.Yield, row.Temperature, row.Timing, row.Story);

    internal static async Task<(Guid SubmitterId, Recipe? Recipe)> LatestAsync(
        DbContext db, Guid family, Guid id, bool approvedOnly, CancellationToken token)
    {
        var query =
            from revision in db.Set<RecipeRevision>().AsNoTracking()
            where revision.FamilyId == family && revision.RecipeId == id
            where !approvedOnly || revision.Status == "approved"
            join member in MemberQueries.NamesForFamily(db, family) on revision.SubmitterId equals member.Id
            orderby revision.Version descending
            select new { Revision = revision, member.Name };
        var row = await query.FirstOrDefaultAsync(token);
        return row is null ? default : (row.Revision.SubmitterId, Read(row.Revision, row.Name));
    }
}
