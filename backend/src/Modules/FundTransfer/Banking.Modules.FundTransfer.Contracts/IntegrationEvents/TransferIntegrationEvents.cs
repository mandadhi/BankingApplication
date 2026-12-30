using Banking.BuildingBlocks.Contracts;

namespace Banking.Modules.FundTransfer.Contracts.IntegrationEvents;

// Published through the Fund Transfer outbox. No account numbers or personal data in payloads.

/// <summary>A high-value transfer needs an employee of <paramref name="BranchCode"/> to review it.</summary>
public sealed record TransferSubmittedForReviewIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredOnUtc,
    Guid TransferId,
    string Reference,
    string Type,
    decimal Amount,
    string Currency,
    string BranchCode) : IntegrationEvent(EventId, OccurredOnUtc);

/// <summary>Whose transfer it is and how much. Null in events published before this was added.</summary>
public sealed record TransferSummary(Guid CustomerId, string Reference, decimal Amount, string Currency);

public sealed record TransferReviewedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredOnUtc,
    Guid TransferId,
    bool Approved,
    string ReviewedBy) : IntegrationEvent(EventId, OccurredOnUtc)
{
    public TransferSummary? Transfer { get; init; }
}

public sealed record TransferCompletedIntegrationEvent(Guid EventId, DateTimeOffset OccurredOnUtc, Guid TransferId, string Type)
    : IntegrationEvent(EventId, OccurredOnUtc)
{
    public TransferSummary? Transfer { get; init; }

    /// <summary>False when the customer saw the result at once: an internal transfer that needed no review.</summary>
    public bool WasDelayed { get; init; }
}

/// <summary>The transfer was approved but could not be executed. No money moved.</summary>
public sealed record TransferFailedIntegrationEvent(Guid EventId, DateTimeOffset OccurredOnUtc, Guid TransferId, string Reason)
    : IntegrationEvent(EventId, OccurredOnUtc)
{
    public TransferSummary? Transfer { get; init; }
}

public sealed record TransferReturnedIntegrationEvent(Guid EventId, DateTimeOffset OccurredOnUtc, Guid TransferId, string Reason)
    : IntegrationEvent(EventId, OccurredOnUtc)
{
    public TransferSummary? Transfer { get; init; }
}
