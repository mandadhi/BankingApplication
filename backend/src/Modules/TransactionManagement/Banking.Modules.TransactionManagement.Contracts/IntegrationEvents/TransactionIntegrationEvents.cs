using Banking.BuildingBlocks.Contracts;

namespace Banking.Modules.TransactionManagement.Contracts.IntegrationEvents;

// Published through the Transaction Management outbox. No account numbers or personal data in payloads.

public sealed record TransactionCompletedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredOnUtc,
    Guid TransactionId,
    string Reference,
    string Type,
    Guid? SourceAccountId,
    Guid? DestinationAccountId,
    decimal Amount,
    string Currency) : IntegrationEvent(EventId, OccurredOnUtc);

public sealed record TransactionFailedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredOnUtc,
    Guid TransactionId,
    string Reference,
    string Type,
    string FailureCode) : IntegrationEvent(EventId, OccurredOnUtc);

public sealed record TransactionReversedIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredOnUtc,
    Guid TransactionId,
    string Reference,
    Guid ReversalTransactionId,
    string ReversalReference) : IntegrationEvent(EventId, OccurredOnUtc);
