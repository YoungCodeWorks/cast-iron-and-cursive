using Microsoft.Extensions.Hosting;

var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres");
var cookbook = postgres.AddDatabase("cookbook");

var root = Path.GetFullPath("../..", builder.AppHostDirectory);
var executable = Path.Combine(root, "artifacts", OperatingSystem.IsWindows() ? "efbundle.exe" : "efbundle");
var migrations = builder.AddExecutable("migrations", executable, root)
    .WithReference(cookbook)
    .WaitFor(cookbook);

var published = builder.Configuration["CAST_IRON_AND_CURSIVE_PUBLISHED"];

IResourceBuilder<ExecutableResource> AddHost(string name, string project, string directory)
{
    if (published is null)
        return builder.AddDotnetProject(name, $"../{project}/{project}.csproj").WithHttpEndpoint();

    var host = builder.AddExecutable(name, "dotnet", Path.Combine(root, "artifacts", directory), $"{project}.dll")
        .WithHttpEndpoint();
    return host.WithEnvironment("ASPNETCORE_URLS", $"http://127.0.0.1:{host.GetEndpoint("http").Property(EndpointProperty.TargetPort)}");
}

var api = AddHost("api", "CastIronAndCursive.Web", "api")
    .WithReference(cookbook)
    .WaitForCompletion(migrations)
    .WithHttpHealthCheck("/health");

if (builder.ExecutionContext.IsRunMode)
{
    var access = builder.AddParameter("photo-access", () => Guid.NewGuid().ToString("N"), secret: true);
    var secret = builder.AddParameter("photo-secret", () => Guid.NewGuid().ToString("N"), secret: true);
    const string bucket = "recipe-photos";
    var storage = builder.AddContainer("photos", "chrislusf/seaweedfs", "4.17")
        .WithArgs("mini", "-dir=/data", "-admin.ui=false")
        .WithEnvironment("AWS_ACCESS_KEY_ID", access)
        .WithEnvironment("AWS_SECRET_ACCESS_KEY", secret)
        .WithEnvironment("S3_BUCKET", bucket)
        .WithHttpEndpoint(targetPort: 8333)
        .WithHttpHealthCheck("/", statusCode: 403);
    api.WithEnvironment("Photos__Endpoint", storage.GetEndpoint("http"))
        .WithEnvironment("Photos__ForcePathStyle", "true")
        .WithEnvironment("Photos__AccessKey", access)
        .WithEnvironment("Photos__SecretKey", secret)
        .WithEnvironment("Photos__Bucket", bucket)
        .WaitFor(storage);

    var preview = postgres.AddDatabase("preview", "cookbook_preview");
    migrations.WithEnvironment("DOTNET_ENVIRONMENT", builder.Environment.EnvironmentName)
        .WithReference(preview).WaitFor(preview);
    api.WithEnvironment("ASPNETCORE_ENVIRONMENT", builder.Environment.EnvironmentName)
        .WithReference(preview).WaitFor(preview);
}

if (published != "api")
{
    var web = AddHost("web", "CastIronAndCursive.Frontend", "frontend")
        .WithEnvironment("ApiOrigin", api.GetEndpoint("http"))
        .WaitFor(api)
        .WithHttpHealthCheck("/health")
        .WithExternalHttpEndpoints();

    if (published is null && builder.ExecutionContext.IsRunMode && builder.Environment.IsDevelopment())
    {
        var callback = builder.AddExecutable("descope-callback", "node", root, "scripts/descope-callback.mjs")
            .WithEnvironment("COOKBOOK_WEB_ORIGIN", web.GetEndpoint("http"))
            .WithEnvironment("DESCOPE_PROJECT_ID", builder.Configuration["DESCOPE_PROJECT_ID"] ?? "")
            .WaitFor(web);
        var key = builder.Configuration["DESCOPE_MANAGEMENT_KEY"];
        if (!string.IsNullOrWhiteSpace(key))
            callback.WithEnvironment("DESCOPE_MANAGEMENT_KEY",
                builder.AddParameter("descope-management-key", () => key, secret: true));
    }
}

builder.Build().Run();

public partial class Program;
