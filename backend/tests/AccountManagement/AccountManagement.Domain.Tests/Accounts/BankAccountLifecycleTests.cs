using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.Accounts.Events;
using Banking.Modules.AccountManagement.Domain.AccountTypes;
using Shouldly;

namespace AccountManagement.Domain.Tests.Accounts;

public sealed class BankAccountLifecycleTests
{
    private static readonly DateTimeOffset Later = BankAccountBuilder.Now.AddHours(1);

    [Fact]
    public void Open_ValidRequest_StartsPendingApprovalWithHistoryAndEvent()
    {
        var account = BankAccount.Open(
            AccountId.New(),
            AccountIdentifier.FromSequence(10_000_000_001),
            Banking.Modules.AccountManagement.Domain.Common.CustomerId.From(Guid.NewGuid()),
            new AccountType("SAVINGS", "Savings", AccountCategory.Savings, true),
            Banking.Modules.AccountManagement.Domain.Common.Currency.From("usd"),
            Banking.Modules.AccountManagement.Domain.Common.BranchReference.From("br001"),
            "maker-1",
            BankAccountBuilder.Now);

        account.Status.ShouldBe(AccountStatus.PendingApproval);
        account.Currency.Code.ShouldBe("USD");
        account.Branch.Code.ShouldBe("BR001");
        account.StatusHistory.ShouldHaveSingleItem().ToStatus.ShouldBe(AccountStatus.PendingApproval);
        account.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<AccountOpenedDomainEvent>();
    }

    [Fact]
    public void Open_InactiveAccountType_Throws()
    {
        var inactive = new AccountType("LEGACY", "Legacy", AccountCategory.Savings, isActive: false);

        var ex = Should.Throw<DomainException>(() => new BankAccountBuilder().WithType(inactive).Build());

        ex.Code.ShouldBe(AccountErrors.AccountTypeInactive);
    }

    [Fact]
    public void Open_NonUtcTimestamp_Throws()
    {
        var local = new DateTimeOffset(2026, 1, 15, 9, 0, 0, TimeSpan.FromHours(5));

        Should.Throw<DomainException>(() => BankAccount.Open(
            AccountId.New(),
            AccountIdentifier.FromSequence(10_000_000_001),
            Banking.Modules.AccountManagement.Domain.Common.CustomerId.From(Guid.NewGuid()),
            new AccountType("SAVINGS", "Savings", AccountCategory.Savings, true),
            Banking.Modules.AccountManagement.Domain.Common.Currency.From("USD"),
            Banking.Modules.AccountManagement.Domain.Common.BranchReference.From("BR001"),
            "maker-1",
            local));
    }

    [Fact]
    public void Activate_ByDifferentUser_BecomesActive()
    {
        var account = new BankAccountBuilder().RequestedBy("maker-1").Build();

        account.Activate("checker-1", Later);

        account.Status.ShouldBe(AccountStatus.Active);
        account.ActivatedAtUtc.ShouldBe(Later);
        account.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<AccountActivatedDomainEvent>();
        account.StatusHistory.Last().FromStatus.ShouldBe(AccountStatus.PendingApproval);
    }

    [Fact]
    public void Activate_BySameUserAsRequester_ViolatesMakerChecker()
    {
        var account = new BankAccountBuilder().RequestedBy("maker-1").Build();

        var ex = Should.Throw<DomainException>(() => account.Activate("maker-1", Later));

        ex.Code.ShouldBe(AccountErrors.MakerCheckerViolation);
        account.Status.ShouldBe(AccountStatus.PendingApproval);
    }

    [Fact]
    public void Freeze_ThenUnfreeze_ReturnsToActive()
    {
        var account = new BankAccountBuilder().InStatus(AccountStatus.Active).Build();

        account.Freeze("Fraud review", "checker-1", Later);
        account.Unfreeze("Review cleared", "checker-1", Later.AddMinutes(5));

        account.Status.ShouldBe(AccountStatus.Active);
        account.StatusHistory.Select(h => h.ToStatus).ShouldBe(
            [AccountStatus.PendingApproval, AccountStatus.Active, AccountStatus.Frozen, AccountStatus.Active]);
    }

    [Fact]
    public void Unfreeze_PendingAccount_IsInvalidTransition()
    {
        var account = new BankAccountBuilder().Build();

        var ex = Should.Throw<DomainException>(() => account.Unfreeze("n/a", "checker-1", Later));

        ex.Code.ShouldBe(AccountErrors.InvalidStatusTransition);
    }

    [Theory]
    [InlineData(AccountStatus.Active)]
    [InlineData(AccountStatus.Frozen)]
    public void Close_WithZeroBalance_FromActiveOrFrozen_Closes(AccountStatus from)
    {
        var account = new BankAccountBuilder().InStatus(from).Build();

        account.Close("Customer request", "checker-1", BankAccountBuilder.ZeroBalance(account), Later);

        account.Status.ShouldBe(AccountStatus.Closed);
        account.ClosedAtUtc.ShouldBe(Later);
    }

    [Fact]
    public void Close_WithNonZeroBalance_Throws()
    {
        var account = new BankAccountBuilder().InStatus(AccountStatus.Active).Build();

        var ex = Should.Throw<DomainException>(() =>
            account.Close("Customer request", "checker-1", BankAccountBuilder.Balance(account, 10.50m), Later));

        ex.Code.ShouldBe(AccountErrors.NonZeroBalance);
        account.Status.ShouldBe(AccountStatus.Active);
    }

    [Fact]
    public void Close_WithBalanceOfAnotherAccount_Throws()
    {
        var account = new BankAccountBuilder().InStatus(AccountStatus.Active).Build();
        var other = new BankAccountBuilder().InStatus(AccountStatus.Active).Build();

        var ex = Should.Throw<DomainException>(() =>
            account.Close("Customer request", "checker-1", BankAccountBuilder.ZeroBalance(other), Later));

        ex.Code.ShouldBe(AccountErrors.BalanceMismatch);
    }

    [Fact]
    public void Close_PendingAccount_IsInvalidTransition()
    {
        var account = new BankAccountBuilder().Build();

        Should.Throw<DomainException>(() => account.Close("n/a", "checker-1", BankAccountBuilder.ZeroBalance(account), Later))
            .Code.ShouldBe(AccountErrors.InvalidStatusTransition);
    }

    [Theory]
    [InlineData(AccountStatus.Closed)]
    [InlineData(AccountStatus.Rejected)]
    public void TerminalStates_RejectEveryTransition(AccountStatus terminal)
    {
        var account = new BankAccountBuilder().InStatus(terminal).Build();

        Should.Throw<DomainException>(() => account.Activate("checker-2", Later));
        Should.Throw<DomainException>(() => account.Freeze("x", "checker-2", Later));
        Should.Throw<DomainException>(() => account.Reject("x", "checker-2", Later));
        Should.Throw<DomainException>(() => account.Close("x", "checker-2", BankAccountBuilder.ZeroBalance(account), Later));
        AccountStatusRules.IsTerminal(terminal).ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Freeze_WithoutReason_Throws(string reason)
    {
        var account = new BankAccountBuilder().InStatus(AccountStatus.Active).Build();

        Should.Throw<DomainException>(() => account.Freeze(reason, "checker-1", Later)).Code.ShouldBe(AccountErrors.ReasonRequired);
    }

    [Theory]
    [InlineData(AccountStatus.PendingApproval, AccountStatus.Active, true)]
    [InlineData(AccountStatus.PendingApproval, AccountStatus.Rejected, true)]
    [InlineData(AccountStatus.PendingApproval, AccountStatus.Frozen, false)]
    [InlineData(AccountStatus.Active, AccountStatus.Frozen, true)]
    [InlineData(AccountStatus.Active, AccountStatus.Closed, true)]
    [InlineData(AccountStatus.Active, AccountStatus.PendingApproval, false)]
    [InlineData(AccountStatus.Frozen, AccountStatus.Active, true)]
    [InlineData(AccountStatus.Frozen, AccountStatus.Closed, true)]
    [InlineData(AccountStatus.Closed, AccountStatus.Active, false)]
    [InlineData(AccountStatus.Rejected, AccountStatus.Active, false)]
    public void StatusRules_MatchDocumentedLifecycle(AccountStatus from, AccountStatus to, bool allowed) =>
        AccountStatusRules.CanTransition(from, to).ShouldBe(allowed);
}
