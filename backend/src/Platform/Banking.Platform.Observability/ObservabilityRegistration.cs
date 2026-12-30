using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Behaviors;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Events;

namespace Banking.Platform.Observability;

public static class ObservabilityRegistration
{
    /// <summary>
    /// Serilog (configured from the <c>Serilog</c> section), correlation context and OpenTelemetry.
    /// OTLP export is enabled only when <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> is configured.
    /// </summary>
    public static IServiceCollection AddPlatformObservability(this IServiceCollection services, IConfiguration configuration, string serviceName)
    {
        services.AddSerilog((sp, logger) => logger
            .ReadFrom.Configuration(configuration)
            .ReadFrom.Services(sp)
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Service", serviceName));

        services.AddHttpContextAccessor();
        services.TryAddSingleton<ICorrelationContext, HttpCorrelationContext>();

        var telemetry = services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .WithTracing(tracing => tracing
                .AddAspNetCoreInstrumentation(o => o.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase))
                .AddHttpClientInstrumentation()
                .AddSqlClientInstrumentation())
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()
                .AddMeter(ApplicationMetrics.MeterName));

        if (!string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            telemetry.UseOtlpExporter();
        }

        return services;
    }

    /// <summary>Correlation id first, then one structured log event per HTTP request (no headers, no bodies).</summary>
    public static IApplicationBuilder UsePlatformObservability(this IApplicationBuilder app)
    {
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseSerilogRequestLogging(options =>
        {
            options.GetLevel = (ctx, _, ex) => ex is not null || ctx.Response.StatusCode >= 500
                ? LogEventLevel.Error
                : ctx.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase) ? LogEventLevel.Verbose : LogEventLevel.Information;
            options.EnrichDiagnosticContext = (diagnostics, ctx) =>
            {
                // 'sub' is a pseudonymous identifier; names, emails and tokens are never logged.
                diagnostics.Set("UserSubject", ctx.User.FindFirst("sub")?.Value ?? "anonymous");
                diagnostics.Set("Endpoint", ctx.GetEndpoint()?.DisplayName ?? "unmatched");
            };
        });
        return app;
    }
}
