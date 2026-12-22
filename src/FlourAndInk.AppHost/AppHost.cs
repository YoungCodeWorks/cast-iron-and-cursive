var builder = DistributedApplication.CreateBuilder(args);

var cookbook = builder.AddPostgres("postgres").AddDatabase("cookbook");

builder.AddDotnetProject("web", "../FlourAndInk.Web/FlourAndInk.Web.csproj")
    .WithReference(cookbook)
    .WaitFor(cookbook)
    .WithHttpHealthCheck("/health")
    .WithExternalHttpEndpoints();

builder.Build().Run();

public partial class Program;
