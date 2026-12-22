using CastIronAndCursive.Family;
using CastIronAndCursive.Recipes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;

namespace CastIronAndCursive.Web;

internal sealed class CookbookDbContext(DbContextOptions<CookbookDbContext> options) : DbContext(options)
{
    internal async Task ApplyMigrationsAsync()
    {
        var pending = (await Database.GetPendingMigrationsAsync()).ToArray();
        while (true)
        {
            try
            {
                await Database.MigrateAsync();
                return;
            }
            catch (PostgresException ex) when (ex.SqlState is PostgresErrorCodes.DuplicateColumn or
                PostgresErrorCodes.DuplicateTable or PostgresErrorCodes.DuplicateObject)
            {
                var remaining = (await Database.GetPendingMigrationsAsync()).ToArray();
                if (remaining.Length >= pending.Length) throw;
                pending = remaining;
            }
        }
    }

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
