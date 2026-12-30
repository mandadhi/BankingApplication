using System.Reflection;
using Banking.BuildingBlocks.Application.Behaviors;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Banking.BuildingBlocks.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Registers MediatR once for all module application assemblies with the platform pipeline.
    /// Behaviour order (outermost first): Logging → Performance → Audit → Authorization → Validation → handler.
    /// </summary>
    public static IServiceCollection AddApplicationPipeline(this IServiceCollection services, IEnumerable<Assembly> handlerAssemblies)
    {
        var assemblies = handlerAssemblies.Distinct().ToArray();
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssemblies(assemblies);
            cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(PerformanceBehavior<,>));
            cfg.AddOpenBehavior(typeof(AuditBehavior<,>));
            cfg.AddOpenBehavior(typeof(AuthorizationBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        // IMeterFactory is provided by the host (ASP.NET Core registers metrics by default).
        services.TryAddSingleton<ApplicationMetrics>();
        services.TryAddSingleton(TimeProvider.System);
        return services;
    }
}
