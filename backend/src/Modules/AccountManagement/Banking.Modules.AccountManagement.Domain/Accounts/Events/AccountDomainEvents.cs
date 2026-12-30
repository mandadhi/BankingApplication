using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Domain.Common;

namespace Banking.Modules.AccountManagement.Domain.Accounts.Events;

public sealed record AccountOpenedDomainEvent(AccountId AccountId, CustomerId CustomerId, string AccountTypeCode, Currency Currency, BranchReference Branch, DateTimeOffset OccurredOnUtc)
    : DomainEvent(OccurredOnUtc);

public sealed record AccountActivatedDomainEvent(AccountId AccountId, CustomerId CustomerId, DateTimeOffset OccurredOnUtc) : DomainEvent(OccurredOnUtc)
{
    public string? ActedBy { get; init; }

    public string? BranchCode { get; init; }
}

public sealed record AccountRejectedDomainEvent(AccountId AccountId, CustomerId CustomerId, DateTimeOffset OccurredOnUtc) : DomainEvent(OccurredOnUtc)
{
    public string? ActedBy { get; init; }

    public string? BranchCode { get; init; }
}

public sealed record AccountFrozenDomainEvent(AccountId AccountId, CustomerId CustomerId, DateTimeOffset OccurredOnUtc) : DomainEvent(OccurredOnUtc);

public sealed record AccountUnfrozenDomainEvent(AccountId AccountId, CustomerId CustomerId, DateTimeOffset OccurredOnUtc) : DomainEvent(OccurredOnUtc);

public sealed record AccountClosedDomainEvent(AccountId AccountId, CustomerId CustomerId, DateTimeOffset OccurredOnUtc) : DomainEvent(OccurredOnUtc);

public sealed record AccountClosureDeclinedDomainEvent(AccountId AccountId, CustomerId CustomerId, DateTimeOffset OccurredOnUtc) : DomainEvent(OccurredOnUtc);
