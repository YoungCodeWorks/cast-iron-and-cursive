using FlourAndInk.Web;
using Npgsql;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot")
});

builder.AddServiceDefaults();
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
var hasDatabase = !string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("cookbook"));
if (hasDatabase)
{
    builder.AddNpgsqlDataSource("cookbook");
    builder.AddFamilyAccess();
}

var app = builder.Build();
app.MapDefaultEndpoints();
app.UseDefaultFiles();
app.UseStaticFiles();

if (hasDatabase)
{
    await Migrations.ApplyAsync(app.Services.GetRequiredService<NpgsqlDataSource>());
    app.Use(async (context, next) =>
    {
        context.Response.Headers.CacheControl = "no-store";
        var request = context.Request;
        if (request.Path.StartsWithSegments("/api") &&
            !HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method) &&
            request.Headers["X-Flour-Ink"] != "1")
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        await next();
    });
    app.UseAuthentication();
    app.MapFamilyAccess();
    app.MapRecipes();
}
else
{
    app.MapGet("/api/me", () => new { member = (object?)null, familyName = (string?)null, googleEnabled = false });
}

app.Run();
