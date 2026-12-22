var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot")
});

builder.AddServiceDefaults();
if (builder.Configuration.GetConnectionString("cookbook") is not null)
{
    builder.AddNpgsqlDataSource("cookbook");
}

var app = builder.Build();
app.MapDefaultEndpoints();
app.UseDefaultFiles();
app.UseStaticFiles();
app.Run();
