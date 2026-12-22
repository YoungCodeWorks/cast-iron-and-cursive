using CastIronAndCursive.Web;
using Npgsql;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot")
});

builder.AddServiceDefaults();
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
var hasDatabase = !string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("cookbook"));
var preview = hasDatabase && FamilyAccess.UsePreview(builder);
if (hasDatabase)
{
    builder.AddNpgsqlDataSource(preview ? "preview" : "cookbook");
    builder.AddFamilyAccess(preview);
}

var app = builder.Build();
app.MapDefaultEndpoints();
app.UseDefaultFiles();
app.UseStaticFiles();

if (hasDatabase)
{
    var database = app.Services.GetRequiredService<NpgsqlDataSource>();
    await Migrations.ApplyAsync(database);
    if (preview)
        await FamilyAccess.SeedPreviewAsync(database);
    app.Use(async (context, next) =>
    {
        context.Response.Headers.CacheControl = "no-store";
        var request = context.Request;
        if (preview && !FamilyAccess.IsLocal(context))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        if (request.Path.StartsWithSegments("/api") &&
            !HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method) &&
            request.Headers["X-Cast-Iron-Cursive"] != "1")
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        await next();
    });
    app.UseAuthentication();
    app.MapFamilyAccess(preview);
    app.MapRecipes();
}
else
{
    app.MapGet("/api/me", () => new { member = (object?)null, familyName = (string?)null, googleEnabled = false, preview = false });
}

app.Run();
