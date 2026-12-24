using CastIronAndCursive.Family;
using CastIronAndCursive.Recipes;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace CastIronAndCursive.Database;

public sealed class CookbookDbContext(DbContextOptions<CookbookDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        FamilySchema.Configure(model);
        RecipeSchema.Configure(model);
    }
}

internal sealed class CookbookDesignFactory : IDesignTimeDbContextFactory<CookbookDbContext>
{
    public CookbookDbContext CreateDbContext(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            ApplicationName = typeof(CookbookDbContext).Assembly.GetName().Name
        });
        var config = builder.Configuration;
        var preview = FamilyModule.UsePreview(config, builder.Environment);
        var connection = config.GetConnectionString(preview ? "preview" : "cookbook");
        var options = new DbContextOptionsBuilder<CookbookDbContext>().UseNpgsql(connection, postgres =>
            // Concurrent bundles can race on successive migrations, including dropping a replaced index.
            postgres.EnableRetryOnFailure(maxRetryCount: 4, maxRetryDelay: TimeSpan.FromSeconds(1),
                errorCodesToAdd: [PostgresErrorCodes.DuplicateColumn, PostgresErrorCodes.DuplicateTable,
                    PostgresErrorCodes.DuplicateObject, PostgresErrorCodes.UndefinedObject]));
        if (preview)
        {
            var expected = new NpgsqlConnectionStringBuilder(connection);
            options.UseSeeding((db, _) => PreviewSeed.Seed(db, expected));
        }
        return new CookbookDbContext(options.Options);
    }
}
