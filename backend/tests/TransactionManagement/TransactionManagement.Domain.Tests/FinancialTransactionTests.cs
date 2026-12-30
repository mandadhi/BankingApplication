using Banking.BuildingBlocks.Domain;
using Banking.Modules.TransactionManagement.Domain;
using Banking.Modules.TransactionManagement.Domain.Ledger;
using Banking.Modules.TransactionManagement.Domain.Limits;
using Banking.Modules.TransactionManagement.Domain.Transactions;
using Shouldly;

namespace TransactionManagement.Domain.Tests;

public sealed class FinancialTransactionTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Deposit_CreditsCustomer_AndDebitsCash()
    {
        var account = Account();
        var t = Post(TransactionType.Deposit, null, account, 100.25m);

        account.AvailableBalance.ShouldBe(100.25m);
        t.Status.ShouldBe(TransactionStatus.Completed);
        t.Entries.Select(e => (e.LedgerAccountId, e.Direction, e.Amount, e.BalanceAfter)).ShouldBe(
        [
            (InternalLedgerAccounts.Get(InternalAccountRole.Cash, "USD").Id, EntryDirection.Debit, 100.25m, null),
            (account.Id, EntryDirection.Credit, 100.25m, 100.25m),
        ]);
    }

    [Fact]
    public void Withdrawal_OfTheWholeBalance_LeavesZero()
    {
        var account = Account(50m);
        Post(TransactionType.Withdrawal, account, null, 50m);
        account.AvailableBalance.ShouldBe(0m);
    }

    [Fact]
    public void Withdrawal_AboveBalance_Throws_AndChangesNothing()
    {
        var account = Account(50m);
        var t = Start(TransactionType.Withdrawal, account, null, 50.01m);

        Code(() => t.Complete(PostingRules.For(t, account, null, "x", "x"), Now)).ShouldBe(TransactionErrors.InsufficientFunds);
        account.AvailableBalance.ShouldBe(50m);
        t.Entries.ShouldBeEmpty();
        t.Status.ShouldBe(TransactionStatus.Processing);
    }

    [Fact]
    public void Transfer_MovesMoneyBetweenAccounts_WithoutCreatingAny()
    {
        var (from, to) = (Account(80m), Account(20m));
        var t = Post(TransactionType.Transfer, from, to, 30m);

        (from.AvailableBalance, to.AvailableBalance).ShouldBe((50m, 50m));
        t.Entries.Sum(e => e.SignedAmount).ShouldBe(0m);
    }

    [Fact]
    public void CrossCurrencyTransfer_BalancesEachCurrencyThroughTheFxAccount()
    {
        var (from, to) = (Account(100m), Account(0m, "EUR"));
        var draft = Draft(TransactionType.Transfer, from, to, 100m) with { DestinationAmount = 90m, DestinationCurrency = "EUR" };
        var t = FinancialTransaction.Initiate(draft, Now);
        t.StartProcessing();
        t.Complete(PostingRules.For(t, from, to, "out", "in"), Now);

        t.Entries.Count.ShouldBe(4);
        t.Entries.GroupBy(e => e.Currency).ShouldAllBe(g => g.Sum(e => e.SignedAmount) == 0m);
        (from.AvailableBalance, to.AvailableBalance).ShouldBe((0m, 90m));
    }

    [Fact]
    public void UnbalancedLines_AreRejected()
    {
        var account = Account();
        var t = Start(TransactionType.Deposit, null, account, 10m);
        PostingLine[] lines =
        [
            PostingLine.Internal(InternalAccountRole.Cash, EntryDirection.Debit, 10m, "USD", "x"),
            PostingLine.Customer(account, EntryDirection.Credit, 11m, "USD", "x"),
        ];

        Code(() => t.Complete(lines, Now)).ShouldBe(TransactionErrors.UnbalancedPosting);
        account.AvailableBalance.ShouldBe(0m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1.001)]
    public void InvalidAmounts_AreRejected(double amount) =>
        Code(() => Start(TransactionType.Deposit, null, Account(), (decimal)amount)).ShouldBe(TransactionErrors.InvalidAmount);

    [Fact]
    public void SameAccount_AndWrongCurrency_AreRejected()
    {
        var account = Account(10m);
        Code(() => Start(TransactionType.Transfer, account, account, 1m)).ShouldBe(TransactionErrors.SameAccount);
        Code(() => FinancialTransaction.Initiate(Draft(TransactionType.Deposit, null, account, 1m) with { DestinationCurrency = "EUR" }, Now))
            .ShouldBe(TransactionErrors.CurrencyMismatch);
    }

    [Theory]
    [InlineData(TransactionStatus.Initiated, TransactionStatus.Processing, true)]
    [InlineData(TransactionStatus.Processing, TransactionStatus.Completed, true)]
    [InlineData(TransactionStatus.Processing, TransactionStatus.Failed, true)]
    [InlineData(TransactionStatus.Completed, TransactionStatus.Reversed, true)]
    [InlineData(TransactionStatus.Initiated, TransactionStatus.Completed, false)]
    [InlineData(TransactionStatus.Failed, TransactionStatus.Completed, false)]
    [InlineData(TransactionStatus.Failed, TransactionStatus.Reversed, false)]
    [InlineData(TransactionStatus.Reversed, TransactionStatus.Completed, false)]
    [InlineData(TransactionStatus.Completed, TransactionStatus.Failed, false)]
    public void Lifecycle(TransactionStatus from, TransactionStatus to, bool allowed) =>
        TransactionStatusRules.CanTransition(from, to).ShouldBe(allowed);

    [Fact]
    public void FailedTransaction_HasNoEntries_AndIsFinal()
    {
        var account = Account(5m);
        var t = Start(TransactionType.Withdrawal, account, null, 10m);
        t.Fail(TransactionErrors.InsufficientFunds, "no", Now);

        t.Entries.ShouldBeEmpty();
        Code(() => t.Complete(PostingRules.For(t, account, null, "x", "x"), Now)).ShouldBe(TransactionErrors.InvalidStatusTransition);
        Code(() => t.EnsureReversibleBy("someone")).ShouldBe(TransactionErrors.NotReversible);
    }

    [Fact]
    public void Reversal_CompensatesEveryEntry_Once()
    {
        var (from, to) = (Account(100m), Account());
        var t = Post(TransactionType.Transfer, from, to, 40m);
        var before = t.Entries.ToList();
        var reversal = Compensate(t, to, from);

        var link = t.ReverseWith(reversal, " wrong account ", "manager", Now);

        (from.AvailableBalance, to.AvailableBalance).ShouldBe((100m, 0m));
        t.Status.ShouldBe(TransactionStatus.Reversed);
        t.Entries.ShouldBe(before);
        (link.OriginalReference, link.ReversalReference, link.Reason).ShouldBe((t.Reference, reversal.Reference, "wrong account"));
        Code(() => t.ReverseWith(reversal, "again", "manager", Now)).ShouldBe(TransactionErrors.AlreadyReversed);
    }

    [Fact]
    public void Reversal_ThatDoesNotMatchTheOriginal_IsRejected()
    {
        var (from, to) = (Account(100m), Account());
        var t = Post(TransactionType.Transfer, from, to, 40m);
        var other = Post(TransactionType.Transfer, to, from, 39m);
        Code(() => t.ReverseWith(other, "r", "manager", Now)).ShouldBe(TransactionErrors.UnbalancedPosting);
    }

    [Fact]
    public void Reversal_NeedsASecondPerson_AndAnOwnTransaction()
    {
        var t = Post(TransactionType.Deposit, null, Account(), 10m);
        Should.NotThrow(() => t.EnsureReversibleBy("manager"));
        Code(() => t.EnsureReversibleBy("maker")).ShouldBe(TransactionErrors.MakerCheckerViolation);

        var account = Account();
        var external = FinancialTransaction.Initiate(Draft(TransactionType.Deposit, null, account, 10m) with { ExternalId = Guid.NewGuid() }, Now);
        external.StartProcessing();
        external.Complete(PostingRules.For(external, null, account, "x", "x"), Now);
        Code(() => external.EnsureReversibleBy("manager")).ShouldBe(TransactionErrors.NotReversible);
    }

    [Fact]
    public void References_AreReadableAndDistinct()
    {
        var references = Enumerable.Range(0, 1000).Select(_ => Start(TransactionType.Deposit, null, Account(), 1m).Reference).ToList();
        references.Distinct().Count().ShouldBe(1000);
        references.ShouldAllBe(r => r.StartsWith("TXN261230", StringComparison.Ordinal) && r.Length == 19);
    }

    [Fact]
    public void Limits_ApplyPerTransactionAndPerDay()
    {
        var limit = new TransactionLimit(TransactionType.Withdrawal, "USD", 100m, 250m, "admin", Now);
        limit.Check(100m, 150m).ShouldBeNull();
        limit.Check(100.01m, 0m)!.Value.Code.ShouldBe(TransactionErrors.PerTransactionLimitExceeded);
        limit.Check(100m, 150.01m)!.Value.Code.ShouldBe(TransactionErrors.DailyLimitExceeded);
        Code(() => limit.Change(300m, 250m, "admin", Now)).ShouldBe(TransactionErrors.InvalidLimit);
        limit.PerTransaction.ShouldBe(100m);
    }

    private static LedgerAccount Account(decimal balance = 0m, string currency = "USD")
    {
        var account = LedgerAccount.OpenForCustomer(Guid.NewGuid(), currency, "BR001", Now);
        if (balance > 0m)
        {
            Post(TransactionType.OpeningBalance, null, account, balance);
        }

        return account;
    }

    private static TransactionDraft Draft(TransactionType type, LedgerAccount? from, LedgerAccount? to, decimal amount) =>
        new(type, TransactionChannel.Branch, Party(from), Party(to), amount, (from ?? to)!.Currency, null, "maker");

    private static AccountParty? Party(LedgerAccount? a) => a is null ? null : new AccountParty(a.Id, Guid.NewGuid(), "BR001", "****1234", a.Currency);

    private static FinancialTransaction Start(TransactionType type, LedgerAccount? from, LedgerAccount? to, decimal amount)
    {
        var t = FinancialTransaction.Initiate(Draft(type, from, to, amount), Now);
        t.StartProcessing();
        return t;
    }

    private static FinancialTransaction Post(TransactionType type, LedgerAccount? from, LedgerAccount? to, decimal amount)
    {
        var t = Start(type, from, to, amount);
        t.Complete(PostingRules.For(t, from, to, "out", "in"), Now);
        return t;
    }

    private static FinancialTransaction Compensate(FinancialTransaction original, LedgerAccount from, LedgerAccount to)
    {
        var accounts = new[] { from, to };
        var t = Start(TransactionType.Reversal, from, to, original.Amount);
        t.Complete([.. original.Entries.Select(e => PostingLine.Compensate(e, accounts.Single(a => a.Id == e.LedgerAccountId), "undo"))], Now);
        return t;
    }

    private static string Code(Action action) => Should.Throw<DomainException>(action).Code;
}
