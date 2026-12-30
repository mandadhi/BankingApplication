using Banking.Modules.AccountManagement.Application.IntegrationEvents;
using Banking.Modules.AccountManagement.Contracts.IntegrationEvents;
using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.Accounts.Events;
using Banking.Modules.AccountManagement.Domain.Common;
using Shouldly;

namespace AccountManagement.Application.Tests.Features;

public sealed class IntegrationEventMapperTests
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 9, 0, 0, TimeSpan.Zero);
    private readonly AccountIntegrationEventMapper _mapper = new();

    [Fact]
    public void Map_AccountOpened_ProducesCreatedEventWithoutAccountNumber()
    {
        var domainEvent = new AccountOpenedDomainEvent(
            AccountId.New(), CustomerId.From(Guid.NewGuid()), "SAVINGS", Currency.From("USD"), BranchReference.From("BR001"), Now);

        var mapped = _mapper.Map(domainEvent).ShouldBeOfType<AccountCreatedIntegrationEvent>();

        mapped.EventId.ShouldBe(domainEvent.EventId);
        mapped.AccountId.ShouldBe(domainEvent.AccountId.Value);
        mapped.BranchCode.ShouldBe("BR001");
        typeof(AccountCreatedIntegrationEvent).GetProperties().ShouldNotContain(p => p.Name.Contains("Number", StringComparison.Ordinal));
    }

    [Fact]
    public void Map_EveryAccountDomainEvent_HasAnIntegrationEvent()
    {
        var id = AccountId.New();
        var customer = CustomerId.From(Guid.NewGuid());
        Banking.BuildingBlocks.Domain.IDomainEvent[] events =
        [
            new AccountActivatedDomainEvent(id, customer, Now),
            new AccountRejectedDomainEvent(id, customer, Now),
            new AccountFrozenDomainEvent(id, customer, Now),
            new AccountUnfrozenDomainEvent(id, customer, Now),
            new AccountClosedDomainEvent(id, customer, Now),
        ];

        events.ShouldAllBe(e => _mapper.Map(e) != null);
    }
}
