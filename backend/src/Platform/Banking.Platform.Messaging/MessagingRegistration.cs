using System.Reflection;
using Banking.BuildingBlocks.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Banking.Platform.Messaging;

public static class MessagingRegistration
{
    /// <summary>Registers the event bus and the integration event type registry (once, by the host).</summary>
    public static IServiceCollection AddPlatformMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<OutboxOptions>()
            .Bind(configuration.GetSection(OutboxOptions.SectionName))
            .Validate(o => o.BatchSize is > 0 and <= 500, "Messaging:Outbox:BatchSize must be between 1 and 500.")
            .Validate(o => o.MaxAttempts > 0, "Messaging:Outbox:MaxAttempts must be positive.")
            .ValidateOnStart();
        services.TryAddSingleton<IntegrationEventTypeRegistry>();
        services.TryAddSingleton<IEventBus, InMemoryEventBus>();
        services.TryAddSingleton(TimeProvider.System);
        return services;
    }

    /// <summary>
    /// Called by a module: publishes the module's integration events from its outbox and allow-lists the event
    /// types declared in its contracts assembly.
    /// </summary>
    public static IServiceCollection AddModuleOutbox<TContext>(this IServiceCollection services, Assembly contractsAssembly)
        where TContext : DbContext, IHasOutbox
    {
        services.AddSingleton(new IntegrationEventAssembly(contractsAssembly));
        services.AddHostedService<OutboxProcessor<TContext>>();
        return services;
    }
}

/// <summary>Contracts assembly whose integration events are registered at startup.</summary>
public sealed record IntegrationEventAssembly(Assembly Assembly);
