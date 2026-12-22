var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres");
var cookbook = postgres.AddDatabase("cookbook");

var root = Path.GetFullPath("../..", builder.AppHostDirectory);
var executable = Path.Combine(root, "artifacts", OperatingSystem.IsWindows() ? "efbundle.exe" : "efbundle");
var migrations = builder.AddExecutable("migrations", executable, root)
    .WithReference(cookbook)
    .WaitFor(cookbook);

var api = builder.AddDotnetProject("api", "../CastIronAndCursive.Web/CastIronAndCursive.Web.csproj")
    .WithHttpEndpoint(env: "ASPNETCORE_HTTP_PORTS")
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

builder.AddDotnetProject("web", "../CastIronAndCursive.Frontend/CastIronAndCursive.Frontend.csproj")
    .WithHttpEndpoint(env: "ASPNETCORE_HTTP_PORTS")
    .WithEnvironment("ApiOrigin", api.GetEndpoint("http"))
    .WaitFor(api)
    .WithHttpHealthCheck("/health")
    .WithExternalHttpEndpoints();

builder.Build().Run();

public partial class Program;
