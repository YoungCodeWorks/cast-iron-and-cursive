using Yarp.ReverseProxy.Transforms;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot")
});

builder.AddServiceDefaults();
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
builder.Logging.AddFilter("Yarp.ReverseProxy.Forwarder", LogLevel.None);

var apiOrigin = builder.Configuration["ApiOrigin"];
var hasApi = !string.IsNullOrWhiteSpace(apiOrigin);
if (hasApi)
{
    if (!Uri.TryCreate(apiOrigin, UriKind.Absolute, out var origin) ||
        origin.Scheme is not ("http" or "https") || origin.UserInfo.Length != 0 ||
        origin.PathAndQuery != "/" || origin.Fragment.Length != 0)
        throw new InvalidOperationException("ApiOrigin must be an HTTP or HTTPS origin.");

    builder.Services.AddHttpForwarder();
}

var app = builder.Build();
app.MapDefaultEndpoints();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapGet("/client-config", () => new { hasApi });
if (hasApi)
{
    foreach (var path in new[] { "/api/{**path}", "/auth/{**path}", "/signin-google" })
        app.MapForwarder(path, apiOrigin!, transforms =>
        {
            transforms.AddOriginalHost();
            transforms.AddXForwarded(ForwardedTransformActions.Set);
        });
}
app.Run();
