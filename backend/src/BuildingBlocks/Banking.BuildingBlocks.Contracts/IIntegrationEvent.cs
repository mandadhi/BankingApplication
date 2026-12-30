namespace Banking.BuildingBlocks.Contracts;

/// <summary>
/// An event published by one module for other modules to consume. Integration events are part of a module's
/// public contract: they are versioned, serialised to the outbox, and must stay backward compatible.
/// </summary>
public interface IIntegrationEvent
{
    Guid EventId { get; }

    DateTimeOffset OccurredOnUtc { get; }
}

/// <summary>Base record for integration events.</summary>
public abstract record IntegrationEvent(Guid EventId, DateTimeOffset OccurredOnUtc) : IIntegrationEvent;
