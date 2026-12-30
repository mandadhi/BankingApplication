using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Application.Settings;
using Banking.BuildingBlocks.Contracts;
using Banking.Modules.AccountManagement.Contracts.IntegrationEvents;
using Banking.Modules.CustomerManagement.Application.Authorization;
using Banking.Modules.CustomerManagement.Application.Features.Applications;
using Banking.Modules.CustomerManagement.Application.IntegrationEvents;
using Banking.Modules.CustomerManagement.Application.ModuleApi;
using Banking.Modules.CustomerManagement.Application.Services;
using Banking.Modules.CustomerManagement.Contracts.Services;
using Banking.Modules.FundTransfer.Contracts.IntegrationEvents;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Banking.Modules.CustomerManagement.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddCustomerManagementApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, includeInternalTypes: true);
        services.AddSingleton<IModulePermissionProvider, CustomerManagementPermissionProvider>();
        services.AddSingleton<ISettingDefinitionProvider, CustomerSettings>();
        services.AddSingleton<CustomerIntegrationEventMapper>();
        services.AddScoped<CustomerAccess>();
        services.AddScoped<CustomerAuditWriter>();
        services.AddScoped<ApplicationPresenter>();
        services.AddScoped<ICustomerModuleApi, CustomerModuleApi>();
        services.AddScoped<IIntegrationEventHandler<AccountActivatedIntegrationEvent>, VerifyCustomerOnAccountActivated>();
        services.AddScoped<IIntegrationEventHandler<AccountClosedIntegrationEvent>, EndRelationshipsOnAccountClosed>();
        services.AddScoped<CustomerNotifier>();
        services.AddScoped<IIntegrationEventHandler<AccountActivatedIntegrationEvent>>(sp => sp.GetRequiredService<CustomerNotifier>());
        services.AddScoped<IIntegrationEventHandler<AccountRejectedIntegrationEvent>>(sp => sp.GetRequiredService<CustomerNotifier>());
        services.AddScoped<IIntegrationEventHandler<AccountClosedIntegrationEvent>>(sp => sp.GetRequiredService<CustomerNotifier>());
        services.AddScoped<IIntegrationEventHandler<AccountClosureDeclinedIntegrationEvent>>(sp => sp.GetRequiredService<CustomerNotifier>());
        services.AddScoped<IIntegrationEventHandler<TransferCompletedIntegrationEvent>>(sp => sp.GetRequiredService<CustomerNotifier>());
        services.AddScoped<IIntegrationEventHandler<TransferReviewedIntegrationEvent>>(sp => sp.GetRequiredService<CustomerNotifier>());
        services.AddScoped<IIntegrationEventHandler<TransferFailedIntegrationEvent>>(sp => sp.GetRequiredService<CustomerNotifier>());
        services.AddScoped<IIntegrationEventHandler<TransferReturnedIntegrationEvent>>(sp => sp.GetRequiredService<CustomerNotifier>());
        return services;
    }
}
