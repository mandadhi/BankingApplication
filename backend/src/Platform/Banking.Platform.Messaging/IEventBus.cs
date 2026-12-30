using Banking.BuildingBlocks.Contracts;

namespace Banking.Platform.Messaging;

/// <summary>
/// Publishes integration events to consumers. The modular monolith uses an in-process implementation; replacing it
/// with a broker-backed one (Service Bus, RabbitMQ) does not affect publishers or consumers.
/// </summary>
public interface IEventBus
{
    Task PublishAsync(IIntegrationEvent integrationEvent, CancellationToken cancellationToken);
}
