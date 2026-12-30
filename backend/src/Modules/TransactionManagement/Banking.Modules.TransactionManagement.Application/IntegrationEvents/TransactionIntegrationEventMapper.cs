using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Contracts;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.TransactionManagement.Contracts.IntegrationEvents;
using Banking.Modules.TransactionManagement.Domain.Transactions;

namespace Banking.Modules.TransactionManagement.Application.IntegrationEvents;

public sealed class TransactionIntegrationEventMapper : IIntegrationEventMapper
{
    public IIntegrationEvent? Map(IDomainEvent domainEvent) => domainEvent switch
    {
        TransactionCompletedDomainEvent e => new TransactionCompletedIntegrationEvent(
            e.EventId, e.OccurredOnUtc, e.TransactionId, e.Reference, e.Type.ToString(), e.SourceAccountId, e.DestinationAccountId, e.Amount, e.Currency),
        TransactionFailedDomainEvent e => new TransactionFailedIntegrationEvent(
            e.EventId, e.OccurredOnUtc, e.TransactionId, e.Reference, e.Type.ToString(), e.FailureCode),
        TransactionReversedDomainEvent e => new TransactionReversedIntegrationEvent(
            e.EventId, e.OccurredOnUtc, e.TransactionId, e.Reference, e.ReversalTransactionId, e.ReversalReference),
        _ => null,
    };
}
