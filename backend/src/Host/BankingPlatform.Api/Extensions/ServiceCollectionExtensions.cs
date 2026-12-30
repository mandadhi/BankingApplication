using System.Globalization;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Asp.Versioning;
using Banking.BuildingBlocks.Application;
using Banking.BuildingBlocks.Application.Auditing;
using Banking.Platform.Audit;
using Banking.Platform.Identity;
using Banking.Platform.Messaging;
using Banking.Platform.Persistence;
using Banking.Platform.Settings;
using BankingPlatform.Api.Configuration;
using BankingPlatform.Api.Middleware;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;

namespace BankingPlatform.Api.Extensions;

internal static class ServiceCollectionExtensions
{
    /// <summary>Registers platform services, then every enabled module from the catalogue, then the HTTP surface.</summary>
    public static IServiceCollection AddBankingPlatform(this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddPlatformMessaging(configuration);
        services.AddPlatformIdentity(configuration, environment);
        services.AddPlatformAudit(configuration);
        services.AddPlatformSettings(configuration);
        services.AddSingleton<DatabaseMigrator>();

        var enabledModules = ModuleCatalog.All
            .Where(m => configuration.GetValue($"Modules:{m.Module.Name}:Enabled", defaultValue: true))
            .ToList();
        foreach (var descriptor in enabledModules)
        {
            descriptor.Module.Register(services, configuration, environment);
        }

        services.AddApplicationPipeline(enabledModules.SelectMany(m => m.Module.ApplicationAssemblies));
        services.AddHttpSurface(configuration, enabledModules);
        return services;
    }

    private static void AddHttpSurface(this IServiceCollection services, IConfiguration configuration, IReadOnlyCollection<ModuleDescriptor> modules)
    {
        var mvc = services.AddControllers()
            .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        foreach (var module in modules)
        {
            mvc.AddApplicationPart(module.PresentationAssembly);
        }

        services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
        {
            ctx.ProblemDetails.Instance = null;
            ctx.ProblemDetails.Extensions["traceId"] = System.Diagnostics.Activity.Current?.TraceId.ToHexString() ?? ctx.HttpContext.TraceIdentifier;
            var correlationId = ctx.HttpContext.RequestServices.GetRequiredService<ICorrelationContext>().CorrelationId;
            if (correlationId is not null)
            {
                ctx.ProblemDetails.Extensions["correlationId"] = correlationId;
            }
        });
        services.AddExceptionHandler<GlobalExceptionHandler>();

        services.AddApiVersioning(o =>
            {
                o.DefaultApiVersion = new ApiVersion(1, 0);
                o.AssumeDefaultVersionWhenUnspecified = false;
                o.ReportApiVersions = true;
                o.ApiVersionReader = new UrlSegmentApiVersionReader();
            })
            .AddMvc()
            .AddApiExplorer(o =>
            {
                o.GroupNameFormat = "'v'VVV";
                o.SubstituteApiVersionInUrl = true;
            })
            // One OpenAPI document per API version (/openapi/v1.json).
            .AddOpenApi(o => o.Document.AddDocumentTransformer<BearerSecuritySchemeTransformer>());

        services.AddRateLimiting(configuration);

        var cors = configuration.GetSection(CorsOptions.SectionName).Get<CorsOptions>() ?? new CorsOptions();
        services.AddCors(o => o.AddPolicy(CorsOptions.PolicyName, policy => policy
            .WithOrigins(cors.AllowedOrigins)
            .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
            .WithHeaders("Authorization", "Content-Type", "If-Match", "X-Correlation-ID", "Idempotency-Key")
            .WithExposedHeaders("X-Correlation-ID", "Location", "ETag", "Idempotency-Replayed")));

        services.Configure<ForwardedHeadersOptions>(o =>
        {
            // Trusted proxies/networks must be configured per environment (KnownProxies / KnownNetworks).
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        });
        services.AddHsts(o =>
        {
            o.MaxAge = TimeSpan.FromDays(365);
            o.IncludeSubDomains = true;
        });
        services.Configure<ApiBehaviorOptions>(o => o.SuppressMapClientErrors = false);
    }

    private static void AddRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var limits = configuration.GetSection(RateLimitingOptions.SectionName).Get<RateLimitingOptions>() ?? new RateLimitingOptions();
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                var problems = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                await problems.WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = context.HttpContext,
                    ProblemDetails =
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Too many requests",
                        Detail = "Rate limit exceeded. Retry later.",
                        Extensions = { ["code"] = "rate_limited" },
                    },
                });
            };
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
            {
                var caller = http.User.FindFirst("sub")?.Value ?? http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                var isWrite = !(HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method) || HttpMethods.IsOptions(http.Request.Method));
                var permits = isWrite ? limits.WritePermitsPerMinute : limits.ReadPermitsPerMinute;
                return RateLimitPartition.GetFixedWindowLimiter(
                    $"{(isWrite ? "w" : "r")}:{caller}",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 });
            });
        });
    }
}
