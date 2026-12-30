using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Contracts;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.FundTransfer.Contracts.IntegrationEvents;
using Banking.Modules.FundTransfer.Domain.Transfers;

namespace Banking.Modules.FundTransfer.Application.IntegrationEvents;

public sealed class TransferIntegrationEventMapper : IIntegrationEventMapper
{
    public IIntegrationEvent? Map(IDomainEvent domainEvent) => domainEvent switch
    {
        TransferSubmittedForReviewDomainEvent e => new TransferSubmittedForReviewIntegrationEvent(
            e.EventId, e.OccurredOnUtc, e.TransferId, e.Reference, e.Type.ToString(), e.Amount, e.Currency, e.BranchCode),
        TransferReviewedDomainEvent e => new TransferReviewedIntegrationEvent(e.EventId, e.OccurredOnUtc, e.TransferId, e.Approved, e.ReviewedBy) { Transfer = Summary(e.Transfer) },
        TransferCompletedDomainEvent e => new TransferCompletedIntegrationEvent(e.EventId, e.OccurredOnUtc, e.TransferId, e.Type.ToString())
        {
            Transfer = Summary(e.Transfer),
            WasDelayed = e.WasReviewed || e.Type == TransferType.Interbank,
        },
        TransferFailedDomainEvent e => new TransferFailedIntegrationEvent(e.EventId, e.OccurredOnUtc, e.TransferId, e.Reason) { Transfer = Summary(e.Transfer) },
        TransferReturnedDomainEvent e => new TransferReturnedIntegrationEvent(e.EventId, e.OccurredOnUtc, e.TransferId, e.Reason) { Transfer = Summary(e.Transfer) },
        _ => null,
    };

    private static TransferSummary Summary(TransferFacts t) => new(t.CustomerId, t.Reference, t.Amount, t.Currency);
}
