using System.Reflection;
using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Modules;
using Banking.BuildingBlocks.Infrastructure.Outbox;
using Banking.Modules.FundTransfer.Application;
using Banking.Modules.FundTransfer.Application.Abstractions;
using Banking.Modules.FundTransfer.Application.IntegrationEvents;
using Banking.Modules.FundTransfer.Contracts.IntegrationEvents;
using Banking.Modules.FundTransfer.Infrastructure.Clearing;
using Banking.Modules.FundTransfer.Infrastructure.Persistence;
using Banking.Modules.FundTransfer.Infrastructure.Persistence.Repositories;
using Banking.Modules.FundTransfer.Infrastructure.Seeding;
using Banking.Platform.Messaging;
using Banking.Platform.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Banking.Modules.FundTransfer.Infrastructure;

/// <summary>Composition entry point of the Fund Transfer module (transfers, exchange rates, cash desk, clearing).</summary>
public sealed class FundTransferModule : IModule
{
    public string Name => "FundTransfer";

    public IReadOnlyCollection<Assembly> ApplicationAssemblies { get; } = [typeof(Application.DependencyInjection).Assembly];

    public void Register(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var options = configuration.GetSection(FundTransferOptions.SectionName).Get<FundTransferOptions>() ?? new FundTransferOptions();
        var syntheticAllowed = environment.IsDevelopment() || environment.IsEnvironment("Testing");
        if (!syntheticAllowed && string.Equals(options.ClearingNetwork, "Synthetic", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The synthetic clearing network is only allowed in the Development and Testing environments.");
        }

        services.AddFundTransferApplication(options);

        services.AddModuleDbContext<FundTransferDbContext>(configuration, FundTransferDbContext.SchemaName, (sp, builder) =>
            builder.AddInterceptors(new DomainEventsToOutboxInterceptor(
                sp.GetRequiredService<TransferIntegrationEventMapper>(),
                sp.GetRequiredService<ICorrelationContext>())));
        services.AddModuleOutbox<FundTransferDbContext>(typeof(TransferSubmittedForReviewIntegrationEvent).Assembly);

        services.AddScoped<IMoneyLedger, MoneyLedger>();
        services.AddScoped<ITransferRepository, TransferRepository>();
        services.AddScoped<IFundTransferUnitOfWork, FundTransferUnitOfWork>();
        services.AddScoped<ITransferQueries, TransferQueries>();
        services.AddScoped<IExchangeRateRepository, ExchangeRateRepository>();
        services.AddScoped<IPartnerBankRepository, PartnerBankRepository>();
        services.AddHostedService<InterbankClearingWorker>();

        if (environment.IsDevelopment())
        {
            services.AddScoped<IDevelopmentDataSeeder, DevelopmentPartnerBankSeeder>();
        }
    }
}
