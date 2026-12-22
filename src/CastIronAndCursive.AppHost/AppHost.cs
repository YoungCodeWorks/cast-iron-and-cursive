var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres");
var cookbook = postgres.AddDatabase("cookbook");

const string backend = "../CastIronAndCursive.Web/CastIronAndCursive.Web.csproj";
var migrations = builder.AddDotnetProject("migrations", backend)
    .WithArgs("--migrate")
    .WithReference(cookbook)
    .WaitFor(cookbook);

var api = builder.AddDotnetProject("api", backend)
    .WithHttpEndpoint(env: "ASPNETCORE_HTTP_PORTS")
    .WithReference(cookbook)
    .WaitForCompletion(migrations)
    .WithHttpHealthCheck("/health");

if (builder.ExecutionContext.IsRunMode)
{
    var preview = postgres.AddDatabase("preview", "cookbook_preview");
    foreach (var project in new[] { migrations, api })
        project.WithEnvironment("ASPNETCORE_ENVIRONMENT", builder.Environment.EnvironmentName)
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
