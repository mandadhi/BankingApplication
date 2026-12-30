using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Application.Settings;
using Banking.BuildingBlocks.Contracts;
using Banking.Modules.AccountManagement.Contracts.IntegrationEvents;
using Banking.Modules.FundTransfer.Contracts.IntegrationEvents;
using Banking.Modules.Operations.Application.Authorization;
using Banking.Modules.Operations.Application.Features.Insights;
using Banking.Modules.Operations.Application.Features.Tasks;
using Banking.Modules.Operations.Application.IntegrationEvents;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Banking.Modules.Operations.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddOperationsApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        services.AddSingleton<IModulePermissionProvider, OperationsPermissionProvider>();
        services.AddSingleton<ISettingDefinitionProvider, OperationsSettings>();
        services.AddScoped<TaskWorkspace>();
        services.AddScoped<AssigneeValidator>();
        services.AddScoped<PerformanceCalculator>();

        services.AddScoped<TaskAutomation>();
        services.AddScoped<IIntegrationEventHandler<AccountCreatedIntegrationEvent>>(sp => sp.GetRequiredService<TaskAutomation>());
        services.AddScoped<IIntegrationEventHandler<AccountActivatedIntegrationEvent>>(sp => sp.GetRequiredService<TaskAutomation>());
        services.AddScoped<IIntegrationEventHandler<AccountRejectedIntegrationEvent>>(sp => sp.GetRequiredService<TaskAutomation>());
        services.AddScoped<IIntegrationEventHandler<TransferSubmittedForReviewIntegrationEvent>>(sp => sp.GetRequiredService<TaskAutomation>());
        services.AddScoped<IIntegrationEventHandler<TransferReviewedIntegrationEvent>>(sp => sp.GetRequiredService<TaskAutomation>());
        return services;
    }
}
