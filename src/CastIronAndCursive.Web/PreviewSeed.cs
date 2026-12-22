using CastIronAndCursive.Family;
using CastIronAndCursive.Recipes;
using Microsoft.EntityFrameworkCore;

namespace CastIronAndCursive.Web;

internal static class PreviewSeed
{
    public static async Task SeedAsync(DbContext db, bool _, CancellationToken token)
    {
        if (db.Database.GetDbConnection().Database != "cookbook_preview" ||
            await FamilyModule.HasFamiliesAsync(db, token))
            return;

        var book = Guid.NewGuid();
        var sam = Guid.NewGuid();
        var lou = Guid.NewGuid();
        FamilyModule.AddPreviewFamily(db, book, sam, lou);
        RecipeModule.AddPreviewRecipes(db, book, sam, lou);
        await db.SaveChangesAsync(token);
    }
}
