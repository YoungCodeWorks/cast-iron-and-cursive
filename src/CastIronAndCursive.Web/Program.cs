using CastIronAndCursive.Family;
using CastIronAndCursive.Recipes;
using CastIronAndCursive.Web;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var migrateOnly = args is ["--migrate"];
var export = args is ["--openapi", _];
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);

var hasDatabase = !string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("cookbook"));
if (migrateOnly && !hasDatabase)
    throw new InvalidOperationException("Configure ConnectionStrings:cookbook before applying migrations.");
var preview = !export && hasDatabase && FamilyModule.UsePreview(builder);
builder.Services.AddCookbookApi(preview);
builder.Services.AddRecipePhotos();
if (export)
    builder.Services.AddDbContext<DbContext, CookbookDbContext>(options => options.UseNpgsql());
else if (hasDatabase)
{
    builder.AddNpgsqlDataSource(preview ? "preview" : "cookbook");
    builder.Services.AddDbContext<DbContext, CookbookDbContext>((services, options) =>
    {
        options.UseNpgsql(services.GetRequiredService<NpgsqlDataSource>());
        if (preview)
            options.UseAsyncSeeding(PreviewSeed.SeedAsync);
    });
}
if (hasDatabase || export)
    builder.AddFamilyAccess(preview);

await using var app = builder.Build();
if (hasDatabase && !export)
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<CookbookDbContext>();
    if (migrateOnly)
    {
        await db.ApplyMigrationsAsync();
        return;
    }
    if ((await db.Database.GetPendingMigrationsAsync()).Any())
        throw new InvalidOperationException("Apply pending database migrations with --migrate before starting the API.");
}

app.MapDefaultEndpoints();
app.MapOpenApi();
app.UseCookbookApi(preview);
if (hasDatabase || export)
{
    app.UseFamilyAccess();
    app.MapFamilyAccess(preview);
    app.MapRecipes();
}
else
{
    app.MapGet("/api/me", () => new SessionResponse(null, null, false, false)).WithName("GetSession");
}

if (export)
    await app.ExportContractAsync(args[1]);
else
    await app.RunAsync();
