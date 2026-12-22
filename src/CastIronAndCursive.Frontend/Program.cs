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
var cookbookHost = builder.Configuration["CookbookHost"];
if (!string.IsNullOrWhiteSpace(cookbookHost))
{
    if (Uri.CheckHostName(cookbookHost) != UriHostNameType.Dns)
        throw new InvalidOperationException("CookbookHost must be a DNS hostname without a scheme or port.");

    app.Use(async (context, next) =>
    {
        var request = context.Request;
        if (string.Equals(request.Host.Host, cookbookHost, StringComparison.OrdinalIgnoreCase))
            context.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        else if (request.Path == "/" || request.Path == "/index.html")
            request.Path = "/beta.html";
        else if (!request.Path.StartsWithSegments("/assets") && request.Path != "/health" && request.Path != "/alive")
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await next(context);
    });
}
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
