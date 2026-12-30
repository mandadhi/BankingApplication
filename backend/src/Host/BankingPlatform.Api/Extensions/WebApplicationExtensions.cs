using System.Text.Json;
using Banking.BuildingBlocks.Application.Modules;
using Banking.Platform.Observability;
using Banking.Platform.Persistence;
using BankingPlatform.Api.Configuration;
using BankingPlatform.Api.Middleware;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Scalar.AspNetCore;

namespace BankingPlatform.Api.Extensions;

internal static partial class WebApplicationExtensions
{
    /// <summary>Middleware order matters: correlation → errors → transport security → CORS → authN → rate limit → authZ.</summary>
    public static WebApplication UseBankingPlatform(this WebApplication app)
    {
        app.UseForwardedHeaders();
        app.UsePlatformObservability();
        app.UseExceptionHandler();
        app.UseStatusCodePages();

        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
        }

        app.UseHttpsRedirection();
        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseCors(CorsOptions.PolicyName);
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseAuthorization();

        app.MapControllers();
        app.MapHealthEndpoints();

        if (app.Configuration.GetValue("OpenApi:Enabled", false))
        {
            app.MapOpenApi().WithDocumentPerVersion().AllowAnonymous();
            app.MapScalarApiReference(o => o.WithTitle("Banking Platform API")).AllowAnonymous();
        }

        return app;
    }

    private static void MapHealthEndpoints(this WebApplication app)
    {
        // Liveness: the process responds. No dependency checks, so a database outage does not restart pods.
        app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false })
            .AllowAnonymous()
            .DisableRateLimiting();

        // Readiness: every module database context can connect.
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
            {
                Predicate = check => check.Tags.Contains(PersistenceRegistration.ReadinessTag),
                ResponseWriter = WriteHealthResponse,
            })
            .AllowAnonymous()
            .DisableRateLimiting();
    }

    private static Task WriteHealthResponse(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        // Exception details are never exposed by health endpoints.
        var payload = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new { name = e.Key, status = e.Value.Status.ToString(), durationMs = (int)e.Value.Duration.TotalMilliseconds }),
        };
        return context.Response.WriteAsync(JsonSerializer.Serialize(payload));
    }

    /// <summary>Development/container convenience: migrate on start-up and seed synthetic data (Development only).</summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app, CancellationToken cancellationToken = default)
    {
        var options = app.Configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>() ?? new DatabaseOptions();
        if (options.ApplyMigrationsOnStartup)
        {
            await app.Services.GetRequiredService<DatabaseMigrator>().MigrateAsync(cancellationToken);
        }

        if (app.Environment.IsDevelopment() && options.SeedDevelopmentData)
        {
            await using var scope = app.Services.CreateAsyncScope();
            foreach (var seeder in scope.ServiceProvider.GetServices<IDevelopmentDataSeeder>().OrderBy(s => s.Order))
            {
                LogSeeding(app.Logger, seeder.GetType().Name);
                await seeder.SeedAsync(cancellationToken);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Running development seeder {Seeder}")]
    private static partial void LogSeeding(ILogger logger, string seeder);
}
