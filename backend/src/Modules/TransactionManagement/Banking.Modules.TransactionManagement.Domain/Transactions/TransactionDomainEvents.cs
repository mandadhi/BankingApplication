using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.TransactionManagement.Domain.Transactions;

public sealed record TransactionCompletedDomainEvent(
    Guid TransactionId, string Reference, TransactionType Type, Guid? SourceAccountId, Guid? DestinationAccountId, decimal Amount, string Currency, DateTimeOffset OccurredOnUtc)
    : DomainEvent(OccurredOnUtc);

public sealed record TransactionFailedDomainEvent(Guid TransactionId, string Reference, TransactionType Type, string FailureCode, DateTimeOffset OccurredOnUtc)
    : DomainEvent(OccurredOnUtc);

public sealed record TransactionReversedDomainEvent(Guid TransactionId, string Reference, Guid ReversalTransactionId, string ReversalReference, DateTimeOffset OccurredOnUtc)
    : DomainEvent(OccurredOnUtc);
