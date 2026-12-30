using System.Reflection;
using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Modules;
using Banking.BuildingBlocks.Infrastructure.Outbox;
using Banking.Modules.TransactionManagement.Application;
using Banking.Modules.TransactionManagement.Application.Abstractions;
using Banking.Modules.TransactionManagement.Application.IntegrationEvents;
using Banking.Modules.TransactionManagement.Contracts.IntegrationEvents;
using Banking.Modules.TransactionManagement.Contracts.Services;
using Banking.Modules.TransactionManagement.Infrastructure.Integration;
using Banking.Modules.TransactionManagement.Infrastructure.Persistence;
using Banking.Modules.TransactionManagement.Infrastructure.Persistence.Repositories;
using Banking.Modules.TransactionManagement.Infrastructure.Seeding;
using Banking.Platform.Messaging;
using Banking.Platform.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Banking.Modules.TransactionManagement.Infrastructure;

/// <summary>Composition entry point of the Transaction Management module (ledger, balances, transactions, limits).</summary>
public sealed class TransactionManagementModule : IModule
{
    public string Name => "TransactionManagement";

    public IReadOnlyCollection<Assembly> ApplicationAssemblies { get; } = [typeof(Application.DependencyInjection).Assembly];

    public void Register(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddTransactionManagementApplication();
        services.AddModuleDbContext<TransactionManagementDbContext>(configuration, TransactionManagementDbContext.SchemaName, (sp, builder) =>
            builder.AddInterceptors(new DomainEventsToOutboxInterceptor(
                sp.GetRequiredService<TransactionIntegrationEventMapper>(),
                sp.GetRequiredService<ICorrelationContext>())));
        services.AddModuleOutbox<TransactionManagementDbContext>(typeof(TransactionCompletedIntegrationEvent).Assembly);

        services.AddScoped<ITransactionStore, TransactionStore>();
        services.AddScoped<ITransactionUnitOfWork, TransactionUnitOfWork>();
        services.AddScoped<ITransactionQueries, TransactionQueries>();
        services.AddSingleton<ILedgerPostingApi, LedgerPostingApi>();

        if (environment.IsDevelopment())
        {
            services.AddScoped<IDevelopmentDataSeeder, DevelopmentTransactionSeeder>();
        }
    }
}
