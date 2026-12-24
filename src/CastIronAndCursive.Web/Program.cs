using CastIronAndCursive.Database;
using CastIronAndCursive.Family;
using CastIronAndCursive.Recipes;
using CastIronAndCursive.Web;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var export = args is ["--openapi", _];
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);

var hasDatabase = !string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("cookbook"));
var preview = !export && hasDatabase && FamilyModule.UsePreview(builder.Configuration, builder.Environment);
builder.Services.AddCookbookApi(preview);
builder.Services.AddRecipePhotos();
if (export)
    builder.Services.AddDbContext<DbContext, CookbookDbContext>(options => options.UseNpgsql());
else if (hasDatabase)
{
    builder.AddFamilySessionKeys<CookbookDbContext>(preview);
    builder.AddNpgsqlDataSource(preview ? "preview" : "cookbook");
    builder.Services.AddDbContext<DbContext, CookbookDbContext>((services, options) =>
        options.UseNpgsql(services.GetRequiredService<NpgsqlDataSource>()));
}
if (hasDatabase || export)
    builder.AddFamilyAccess(preview, export);

await using var app = builder.Build();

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
    app.MapGet("/api/me", () => new SessionResponse(null, null, false)).WithName("GetSession");
}

if (export)
    await app.ExportContractAsync(args[1]);
else
    await app.RunAsync();
