using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Contracts;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Contracts.IntegrationEvents;
using Banking.Modules.AccountManagement.Domain.Accounts.Events;

namespace Banking.Modules.AccountManagement.Application.IntegrationEvents;

/// <summary>Explicit translation of internal domain events into the module's published contract.</summary>
public sealed class AccountIntegrationEventMapper : IIntegrationEventMapper
{
    public IIntegrationEvent? Map(IDomainEvent domainEvent) => domainEvent switch
    {
        AccountOpenedDomainEvent e => new AccountCreatedIntegrationEvent(
            e.EventId, e.OccurredOnUtc, e.AccountId.Value, e.CustomerId.Value, e.AccountTypeCode, e.Currency.Code, e.Branch.Code),
        AccountActivatedDomainEvent e => new AccountActivatedIntegrationEvent(e.EventId, e.OccurredOnUtc, e.AccountId.Value, e.CustomerId.Value, e.ActedBy, e.BranchCode),
        AccountRejectedDomainEvent e => new AccountRejectedIntegrationEvent(e.EventId, e.OccurredOnUtc, e.AccountId.Value, e.CustomerId.Value, e.ActedBy, e.BranchCode),
        AccountFrozenDomainEvent e => new AccountFrozenIntegrationEvent(e.EventId, e.OccurredOnUtc, e.AccountId.Value, e.CustomerId.Value),
        AccountUnfrozenDomainEvent e => new AccountUnfrozenIntegrationEvent(e.EventId, e.OccurredOnUtc, e.AccountId.Value, e.CustomerId.Value),
        AccountClosedDomainEvent e => new AccountClosedIntegrationEvent(e.EventId, e.OccurredOnUtc, e.AccountId.Value, e.CustomerId.Value),
        AccountClosureDeclinedDomainEvent e => new AccountClosureDeclinedIntegrationEvent(e.EventId, e.OccurredOnUtc, e.AccountId.Value, e.CustomerId.Value),
        _ => null,
    };
}
