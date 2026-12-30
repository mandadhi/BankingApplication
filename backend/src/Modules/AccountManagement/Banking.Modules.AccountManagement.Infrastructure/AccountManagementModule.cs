using System.Reflection;
using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Modules;
using Banking.BuildingBlocks.Infrastructure.Outbox;
using Banking.Modules.AccountManagement.Application;
using Banking.Modules.AccountManagement.Application.Abstractions;
using Banking.Modules.AccountManagement.Application.IntegrationEvents;
using Banking.Modules.AccountManagement.Contracts.IntegrationEvents;
using Banking.Modules.AccountManagement.Infrastructure.Integrations;
using Banking.Modules.AccountManagement.Infrastructure.Persistence;
using Banking.Modules.AccountManagement.Infrastructure.Persistence.Repositories;
using Banking.Modules.AccountManagement.Infrastructure.Seeding;
using Banking.Platform.Messaging;
using Banking.Platform.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Banking.Modules.AccountManagement.Infrastructure;

/// <summary>Composition entry point of the Account Management module, listed in the host's module catalogue.</summary>
public sealed class AccountManagementModule : IModule
{
    public string Name => "AccountManagement";

    public IReadOnlyCollection<Assembly> ApplicationAssemblies { get; } = [typeof(Application.DependencyInjection).Assembly];

    public void Register(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddAccountManagementApplication();

        services.AddModuleDbContext<AccountManagementDbContext>(configuration, AccountManagementDbContext.SchemaName, (sp, options) =>
            options.AddInterceptors(new DomainEventsToOutboxInterceptor(
                sp.GetRequiredService<AccountIntegrationEventMapper>(),
                sp.GetRequiredService<ICorrelationContext>())));
        services.AddModuleOutbox<AccountManagementDbContext>(typeof(AccountCreatedIntegrationEvent).Assembly);

        services.AddScoped<IBankAccountRepository, BankAccountRepository>();
        services.AddScoped<IAccountTypeRepository, AccountTypeRepository>();
        services.AddScoped<IAccountManagementUnitOfWork, AccountManagementUnitOfWork>();
        services.AddScoped<IAccountNumberGenerator, SqlAccountNumberGenerator>();
        services.AddScoped<IAccountQueries, AccountQueries>();
        services.AddScoped<IUnsettledTransferCheck, FundTransferUnsettledCheck>();

        RegisterIntegrations(services, configuration, environment);
    }

    private static void RegisterIntegrations(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var section = configuration.GetSection(AccountIntegrationOptions.SectionName);
        var options = section.Get<AccountIntegrationOptions>() ?? new AccountIntegrationOptions();
        services.Configure<AccountIntegrationOptions>(section);

        var syntheticAllowed = environment.IsDevelopment() || environment.IsEnvironment("Testing");
        if (!syntheticAllowed && (options.CustomerVerification == IntegrationMode.Synthetic || options.BalanceProvider == IntegrationMode.Synthetic))
        {
            throw new InvalidOperationException("Synthetic Account Management integrations are only allowed in the Development and Testing environments.");
        }

        switch (options.CustomerVerification)
        {
            case IntegrationMode.Synthetic:
                services.AddSingleton<ICustomerEligibilityService, SyntheticCustomerEligibilityService>();
                break;
            case IntegrationMode.Module:
                services.AddScoped<ICustomerEligibilityService, CustomerModuleEligibilityService>();
                break;
            default:
                services.AddSingleton<ICustomerEligibilityService, UnavailableCustomerEligibilityService>();
                break;
        }

        switch (options.BalanceProvider)
        {
            case IntegrationMode.Synthetic:
                services.AddSingleton<IAccountBalanceProvider, SyntheticAccountBalanceProvider>();
                break;
            case IntegrationMode.Module:
                services.AddScoped<IAccountBalanceProvider, LedgerAccountBalanceProvider>();
                break;
            default:
                services.AddSingleton<IAccountBalanceProvider, UnavailableAccountBalanceProvider>();
                break;
        }

        if (environment.IsDevelopment())
        {
            services.AddScoped<IDevelopmentDataSeeder, DevelopmentAccountSeeder>();
        }
    }
}
