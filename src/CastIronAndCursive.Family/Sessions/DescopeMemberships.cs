using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CastIronAndCursive.Family;

internal static class DescopeMemberships
{
    public static IQueryable<MemberRow> Active(DbContext db, string issuer, string subject) =>
        db.Set<MemberRow>().Where(m => m.DescopeIssuer == issuer && m.DescopeSubject == subject && m.RemovalId == null);

    public static async Task<bool> BindSampleOrganizerAsync(
        DbContext db, string issuer, string subject, CancellationToken token)
    {
        var memberships = Active(db, issuer, subject);
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
            if (await memberships.AnyAsync(token))
                return await memberships.AnyAsync(m => m.Role == "organizer", token);

            var claimed = await db.Set<MemberRow>()
                .Where(m => m.DescopeIssuer == FamilyModule.SampleIssuer && m.DescopeSubject == "organizer"
                    && m.Role == "organizer" && m.RemovalId == null)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(m => m.DescopeIssuer, issuer)
                    .SetProperty(m => m.DescopeSubject, subject)
                    .SetProperty(m => m.SessionVersion, Guid.NewGuid()), token);
            if (claimed != 1)
                return false;

            var second = new FamilyRow { Id = Guid.NewGuid(), Name = "The Garden Table" };
            db.Add(second);
            db.Add(new MemberRow
            {
                FamilyId = second.Id,
                Name = "Sam",
                Role = "contributor",
                DescopeIssuer = issuer,
                DescopeSubject = subject
            });
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return true;
        }
        catch (Exception error) when (error.GetBaseException() is PostgresException
            { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    public static async Task BootstrapOwnerAsync(
        DbContext db, string? family, string? ownerName, string issuer, string subject, CancellationToken token)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
            if (await FamilyModule.HasFamiliesAsync(db, token))
                return;

            var book = new FamilyRow
            {
                Id = Guid.NewGuid(),
                Name = string.IsNullOrWhiteSpace(family) ? "Our Family" : family.Trim()
            };
            db.Add(book);
            db.Add(new MemberRow
            {
                FamilyId = book.Id,
                Name = string.IsNullOrWhiteSpace(ownerName) ? "Owner" : ownerName.Trim(),
                Role = "owner",
                DescopeIssuer = issuer,
                DescopeSubject = subject
            });
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }
        catch (Exception error) when (error.GetBaseException() is PostgresException
            { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            if (!await FamilyModule.HasFamiliesAsync(db, token))
                throw;
        }
    }
}
