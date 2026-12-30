namespace Banking.BuildingBlocks.Contracts;

/// <summary>
/// Consumer of an integration event. Handlers must be idempotent: the outbox guarantees at-least-once delivery.
/// </summary>
public interface IIntegrationEventHandler<in TEvent>
    where TEvent : IIntegrationEvent
{
    Task HandleAsync(TEvent integrationEvent, CancellationToken cancellationToken);
}
