using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Application.Settings;
using Banking.Modules.AccountManagement.Application.Authorization;
using Banking.Modules.AccountManagement.Application.IntegrationEvents;
using Banking.Modules.AccountManagement.Application.ModuleApi;
using Banking.Modules.AccountManagement.Contracts.Services;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Banking.Modules.AccountManagement.Application;

public static class DependencyInjection
{
    /// <summary>MediatR handlers are registered by the host for all modules; this adds the module's own services.</summary>
    public static IServiceCollection AddAccountManagementApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        services.AddSingleton<IModulePermissionProvider, AccountManagementPermissionProvider>();
        services.AddScoped<AccountAccessPolicy>();
        services.AddSingleton<ISettingDefinitionProvider, AccountSettings>();
        services.AddScoped<Features.Accounts.Commands.ReviewAccount.ScopedAccountLoader>();
        services.AddSingleton<AccountIntegrationEventMapper>();
        services.AddScoped<IAccountModuleApi, AccountModuleApi>();
        return services;
    }
}
