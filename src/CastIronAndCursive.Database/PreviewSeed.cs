using CastIronAndCursive.Family;
using CastIronAndCursive.Recipes;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CastIronAndCursive.Database;

internal static class PreviewSeed
{
    public static void Seed(DbContext db, NpgsqlConnectionStringBuilder expected)
    {
        var actual = (NpgsqlConnection)db.Database.GetDbConnection();
        if (actual.Host != expected.Host || actual.Port != expected.Port ||
            actual.Database != expected.Database)
            return;

        if (!db.Database.GetAppliedMigrations().Any() || FamilyModule.HasFamilies(db))
            return;

        var book = Guid.NewGuid();
        var sam = Guid.NewGuid();
        var lou = Guid.NewGuid();
        FamilyModule.AddPreviewFamily(db, book, sam, lou);
        RecipeModule.AddPreviewRecipes(db, book, sam, lou);
        db.SaveChanges();
    }
}
