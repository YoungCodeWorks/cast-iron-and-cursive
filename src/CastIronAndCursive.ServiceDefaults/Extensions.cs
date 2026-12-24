using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Microsoft.Extensions.Hosting;

public static class Extensions
{
    public static void AddServiceDefaults(this IHostApplicationBuilder builder)
    {
        if (builder.Configuration["PORT"] is { Length: > 0 } port)
            builder.Configuration["HTTP_PORTS"] = port;

        builder.Services.AddHealthChecks();
        builder.Logging.AddOpenTelemetry();
        var telemetry = builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics => metrics.AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation().AddRuntimeInstrumentation())
            .WithTracing(traces => traces.AddHttpClientInstrumentation(options =>
                options.FilterHttpRequestMessage = request =>
                    !string.Equals(request.RequestUri?.AbsolutePath.TrimEnd('/'), "/auth/descope/callback", StringComparison.OrdinalIgnoreCase))
                .AddAspNetCoreInstrumentation(options => options.Filter = context =>
                    context.Request.Path != "/health" && context.Request.Path != "/alive"
                    && !context.Request.Path.StartsWithSegments("/auth/descope/callback")));

        if (!string.IsNullOrEmpty(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            telemetry.UseOtlpExporter();
        }
    }

    public static void MapDefaultEndpoints(this WebApplication app)
    {
        app.MapHealthChecks("/health");
        app.MapHealthChecks("/alive", new HealthCheckOptions { Predicate = _ => false });
    }
}
