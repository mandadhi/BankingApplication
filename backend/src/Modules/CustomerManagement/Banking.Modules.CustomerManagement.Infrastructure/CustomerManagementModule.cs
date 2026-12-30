using System.Reflection;
using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Modules;
using Banking.BuildingBlocks.Infrastructure.Outbox;
using Banking.Modules.CustomerManagement.Application;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Application.IntegrationEvents;
using Banking.Modules.CustomerManagement.Contracts.IntegrationEvents;
using Banking.Modules.CustomerManagement.Infrastructure.Documents;
using Banking.Modules.CustomerManagement.Infrastructure.Persistence;
using Banking.Modules.CustomerManagement.Infrastructure.Persistence.Repositories;
using Banking.Modules.CustomerManagement.Infrastructure.Seeding;
using Banking.Platform.Messaging;
using Banking.Platform.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Banking.Modules.CustomerManagement.Infrastructure;

/// <summary>Composition entry point of the Customer Management module.</summary>
public sealed class CustomerManagementModule : IModule
{
    public string Name => "CustomerManagement";

    public IReadOnlyCollection<Assembly> ApplicationAssemblies { get; } = [typeof(Application.DependencyInjection).Assembly];

    public void Register(IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        services.AddCustomerManagementApplication();

        var section = configuration.GetSection(CustomerManagementOptions.SectionName);
        var options = section.Get<CustomerManagementOptions>() ?? new CustomerManagementOptions();
        if (options.NationalIdHashKey.Length < 32)
        {
            throw new InvalidOperationException(
                $"{CustomerManagementOptions.SectionName}:NationalIdHashKey must be set to a secret of at least 32 characters.");
        }

        services.Configure<CustomerManagementOptions>(section);

        services.AddModuleDbContext<CustomerManagementDbContext>(configuration, CustomerManagementDbContext.SchemaName, (sp, builder) =>
            builder.AddInterceptors(new DomainEventsToOutboxInterceptor(
                sp.GetRequiredService<CustomerIntegrationEventMapper>(),
                sp.GetRequiredService<ICorrelationContext>())));
        services.AddModuleOutbox<CustomerManagementDbContext>(typeof(CustomerRegisteredIntegrationEvent).Assembly);

        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<ICustomerManagementUnitOfWork, CustomerManagementUnitOfWork>();
        services.AddScoped<ICustomerQueries, CustomerQueries>();
        services.AddScoped<ICustomerApplicationRepository, CustomerApplicationRepository>();
        services.AddScoped<ICustomerDocumentRepository, CustomerDocumentRepository>();
        services.AddScoped<ICustomerRelationshipRepository, CustomerRelationshipRepository>();
        services.AddScoped<ICustomerNotificationStore, CustomerNotificationStore>();
        services.AddScoped<ICustomerAuditLogStore, CustomerAuditLogStore>();
        services.AddSingleton<INationalIdProtector, HmacNationalIdProtector>();
        services.AddSingleton(DocumentCipher.FromBase64(options.DocumentEncryptionKey));
        services.AddScoped<IDocumentVault, EncryptedDocumentVault>();

        if (environment.IsDevelopment())
        {
            services.AddScoped<IDevelopmentDataSeeder, DevelopmentCustomerSeeder>();
        }
    }
}
