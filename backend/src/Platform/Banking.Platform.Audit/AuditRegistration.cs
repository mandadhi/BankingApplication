using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Security;
using Banking.Platform.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Banking.Platform.Audit;

public static class AuditRegistration
{
    public static IServiceCollection AddPlatformAudit(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddModuleDbContext<AuditDbContext>(configuration, AuditDbContext.Schema);
        services.AddSingleton<IAuditTrail, DatabaseAuditTrail>();
        services.AddScoped<AuditTrailReader>();
        services.AddSingleton<IModulePermissionProvider, AuditPermissionProvider>();
        return services;
    }
}
