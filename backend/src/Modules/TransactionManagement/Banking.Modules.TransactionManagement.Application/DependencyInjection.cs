using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Application.Settings;
using Banking.Modules.TransactionManagement.Application.Authorization;
using Banking.Modules.TransactionManagement.Application.IntegrationEvents;
using Banking.Modules.TransactionManagement.Application.ModuleApi;
using Banking.Modules.TransactionManagement.Application.Services;
using Banking.Modules.TransactionManagement.Contracts.Services;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Banking.Modules.TransactionManagement.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddTransactionManagementApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        services.AddSingleton<IModulePermissionProvider, TransactionPermissionProvider>();
        services.AddSingleton<ISettingDefinitionProvider, TransactionSettings>();
        services.AddSingleton<TransactionIntegrationEventMapper>();
        services.AddScoped<TransactionProcessor>();
        services.AddScoped<MoneyMovement>();
        services.AddScoped<ILedgerPostingService, LedgerPostingService>();
        services.AddScoped<ITransactionModuleApi, TransactionModuleApi>();
        return services;
    }
}
