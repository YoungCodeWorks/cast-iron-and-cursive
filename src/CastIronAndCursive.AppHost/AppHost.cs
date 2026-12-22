var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres");
var cookbook = postgres.AddDatabase("cookbook");

var web = builder.AddDotnetProject("web", "../CastIronAndCursive.Web/CastIronAndCursive.Web.csproj")
    .WithReference(cookbook)
    .WaitFor(cookbook)
    .WithHttpHealthCheck("/health")
    .WithExternalHttpEndpoints();

if (builder.ExecutionContext.IsRunMode)
{
    var preview = postgres.AddDatabase("preview", "cookbook_preview");
    web.WithReference(preview).WaitFor(preview);
}

builder.Build().Run();

public partial class Program;
