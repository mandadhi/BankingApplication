using Banking.BuildingBlocks.Contracts;

namespace Banking.Modules.AccountManagement.Contracts.IntegrationEvents;

// Integration events published by Account Management through its outbox.
// Payloads deliberately exclude the account number and any personal data: consumers that need more must call
// IAccountModuleApi, which applies its own authorization.

public sealed record AccountCreatedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredOnUtc,
    Guid AccountId,
    Guid CustomerId,
    string AccountTypeCode,
    string Currency,
    string BranchCode) : IntegrationEvent(EventId, OccurredOnUtc);

/// <summary>
/// The account was approved. <c>ActedBy</c> (approver subject id) and <c>BranchCode</c> were added later and are
/// null in events written before they existed.
/// </summary>
public sealed record AccountActivatedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredOnUtc,
    Guid AccountId,
    Guid CustomerId,
    string? ActedBy = null,
    string? BranchCode = null) : IntegrationEvent(EventId, OccurredOnUtc);

/// <summary>The application was declined. <c>ActedBy</c> and <c>BranchCode</c> are null in older events.</summary>
public sealed record AccountRejectedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredOnUtc,
    Guid AccountId,
    Guid CustomerId,
    string? ActedBy = null,
    string? BranchCode = null) : IntegrationEvent(EventId, OccurredOnUtc);

public sealed record AccountFrozenIntegrationEvent(Guid EventId, DateTimeOffset OccurredOnUtc, Guid AccountId, Guid CustomerId)
    : IntegrationEvent(EventId, OccurredOnUtc);

public sealed record AccountUnfrozenIntegrationEvent(Guid EventId, DateTimeOffset OccurredOnUtc, Guid AccountId, Guid CustomerId)
    : IntegrationEvent(EventId, OccurredOnUtc);

public sealed record AccountClosedIntegrationEvent(Guid EventId, DateTimeOffset OccurredOnUtc, Guid AccountId, Guid CustomerId)
    : IntegrationEvent(EventId, OccurredOnUtc);

/// <summary>The bank declined the customer's request to close the account; it stays open.</summary>
public sealed record AccountClosureDeclinedIntegrationEvent(Guid EventId, DateTimeOffset OccurredOnUtc, Guid AccountId, Guid CustomerId)
    : IntegrationEvent(EventId, OccurredOnUtc);
