using System.Collections.Concurrent;
using System.Reflection;
using Banking.BuildingBlocks.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace Banking.Platform.Messaging;

/// <summary>
/// Dispatches an integration event to every registered <see cref="IIntegrationEventHandler{TEvent}"/> in the
/// process, inside a fresh DI scope. Consumers in different modules never share a DbContext because each module
/// has its own context type. A failing handler fails the publish; the outbox retries the whole event, so handlers
/// must be idempotent.
/// </summary>
public sealed class InMemoryEventBus(IServiceScopeFactory scopeFactory) : IEventBus
{
    private static readonly ConcurrentDictionary<Type, MethodInfo> DispatchMethods = new();

    public Task PublishAsync(IIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        var method = DispatchMethods.GetOrAdd(
            integrationEvent.GetType(),
            t => typeof(InMemoryEventBus).GetMethod(nameof(DispatchAsync), BindingFlags.NonPublic | BindingFlags.Instance)!.MakeGenericMethod(t));
        return (Task)method.Invoke(this, [integrationEvent, cancellationToken])!;
    }

    private async Task DispatchAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken)
        where TEvent : IIntegrationEvent
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        foreach (var handler in scope.ServiceProvider.GetServices<IIntegrationEventHandler<TEvent>>())
        {
            await handler.HandleAsync(integrationEvent, cancellationToken);
        }
    }
}
