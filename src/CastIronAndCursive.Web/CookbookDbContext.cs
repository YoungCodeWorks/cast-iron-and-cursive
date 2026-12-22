using CastIronAndCursive.Family;
using CastIronAndCursive.Recipes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CastIronAndCursive.Web;

internal sealed class CookbookDbContext(DbContextOptions<CookbookDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder model)
    {
        FamilySchema.Configure(model);
        RecipeSchema.Configure(model);
    }
}

internal sealed class CookbookDesignFactory : IDesignTimeDbContextFactory<CookbookDbContext>
{
    public CookbookDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<CookbookDbContext>().UseNpgsql().Options);
}
