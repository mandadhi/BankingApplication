using Banking.BuildingBlocks.Contracts;

namespace Banking.Modules.CustomerManagement.Contracts.IntegrationEvents;

// Published through the Customer Management outbox. No personal data in payloads.

public sealed record CustomerRegisteredIntegrationEvent(Guid EventId, DateTimeOffset OccurredOnUtc, Guid CustomerId)
    : IntegrationEvent(EventId, OccurredOnUtc);

/// <summary><c>Status</c> is Prospect, Active, Suspended or Closed.</summary>
public sealed record CustomerStatusChangedIntegrationEvent(Guid EventId, DateTimeOffset OccurredOnUtc, Guid CustomerId, string Status)
    : IntegrationEvent(EventId, OccurredOnUtc);

public sealed record CustomerVerifiedIntegrationEvent(Guid EventId, DateTimeOffset OccurredOnUtc, Guid CustomerId)
    : IntegrationEvent(EventId, OccurredOnUtc);
