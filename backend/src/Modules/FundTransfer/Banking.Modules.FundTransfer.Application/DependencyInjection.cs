using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Application.Settings;
using Banking.Modules.FundTransfer.Application.Abstractions;
using Banking.Modules.FundTransfer.Application.Authorization;
using Banking.Modules.FundTransfer.Application.Features.Cash;
using Banking.Modules.FundTransfer.Application.IntegrationEvents;
using Banking.Modules.FundTransfer.Application.ModuleApi;
using Banking.Modules.FundTransfer.Application.Services;
using Banking.Modules.FundTransfer.Contracts.Services;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Banking.Modules.FundTransfer.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddFundTransferApplication(this IServiceCollection services, FundTransferOptions options)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        services.AddSingleton(options);
        services.AddSingleton<IModulePermissionProvider, FundTransferPermissionProvider>();
        services.AddSingleton<TransferIntegrationEventMapper>();
        services.AddSingleton<ISettingDefinitionProvider, FundTransferSettings>();
        services.AddScoped<TransferExecutor>();
        services.AddScoped<FxQuoter>();
        services.AddScoped<CashDesk>();
        services.AddScoped<IFundTransferModuleApi, FundTransferModuleApi>();
        if (string.Equals(options.ClearingNetwork, "Synthetic", StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IInterbankClearingProcessor, SyntheticInterbankClearing>();
        }
        else
        {
            services.AddScoped<IInterbankClearingProcessor, UnavailableInterbankClearing>();
        }

        return services;
    }
}
