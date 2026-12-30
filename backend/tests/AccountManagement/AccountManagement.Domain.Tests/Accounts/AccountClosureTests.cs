using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.Accounts.Events;
using Shouldly;

namespace AccountManagement.Domain.Tests.Accounts;

public sealed class AccountClosureTests
{
    private static readonly DateTimeOffset Later = BankAccountBuilder.Now.AddHours(1);

    private static BankAccount Requested()
    {
        var account = new BankAccountBuilder().InStatus(AccountStatus.Active).Build();
        account.RequestClosure(" Moving abroad ", "alice", BankAccountBuilder.ZeroBalance(account), false, Later);
        return account;
    }

    private static string CodeOf(Action action) => Should.Throw<DomainException>(action).Code;

    [Fact]
    public void Request_LeavesTheAccountUsable_UntilAManagerApproves()
    {
        var account = Requested();
        account.Status.ShouldBe(AccountStatus.Active);
        account.ClosureRequests.ShouldHaveSingleItem().Status.ShouldBe(ClosureRequestStatus.Pending);

        account.ApproveClosure("manager", BankAccountBuilder.ZeroBalance(account), false, Later);
        account.Status.ShouldBe(AccountStatus.Closed);
        account.ClosureRequests.Single().Status.ShouldBe(ClosureRequestStatus.Approved);
        account.StatusHistory.Last().ChangedBy.ShouldBe("manager");
    }

    [Theory]
    [InlineData(AccountStatus.PendingApproval)]
    [InlineData(AccountStatus.Frozen)]
    [InlineData(AccountStatus.Closed)]
    public void Request_NeedsAnActiveAccount(AccountStatus status)
    {
        var account = new BankAccountBuilder().InStatus(status).Build();
        CodeOf(() => account.RequestClosure("x", "alice", BankAccountBuilder.ZeroBalance(account), false, Later)).ShouldBe(AccountErrors.ClosureNotAvailable);
    }

    [Fact]
    public void MoneyOrOpenTransfers_BlockBothSteps()
    {
        var active = new BankAccountBuilder().InStatus(AccountStatus.Active).Build();
        CodeOf(() => active.RequestClosure("x", "alice", BankAccountBuilder.Balance(active, 0.01m), false, Later)).ShouldBe(AccountErrors.NonZeroBalance);
        CodeOf(() => active.RequestClosure("x", "alice", BankAccountBuilder.ZeroBalance(active), true, Later)).ShouldBe(AccountErrors.UnsettledTransfers);

        var requested = Requested();
        CodeOf(() => requested.ApproveClosure("manager", BankAccountBuilder.Balance(requested, 5m), false, Later)).ShouldBe(AccountErrors.NonZeroBalance);
        CodeOf(() => requested.ApproveClosure("manager", BankAccountBuilder.ZeroBalance(requested), true, Later)).ShouldBe(AccountErrors.UnsettledTransfers);
        requested.ClosureRequests.Single().Status.ShouldBe(ClosureRequestStatus.Pending);
    }

    [Fact]
    public void OnlyOneRequestAtATime_ButAgainAfterADecision()
    {
        var account = Requested();
        CodeOf(() => account.RequestClosure("x", "alice", BankAccountBuilder.ZeroBalance(account), false, Later)).ShouldBe(AccountErrors.ClosureAlreadyRequested);
        account.DeclineClosure("Card debt is open", "manager", Later);
        account.DomainEvents.OfType<AccountClosureDeclinedDomainEvent>().ShouldHaveSingleItem().CustomerId.ShouldBe(account.CustomerId);
        account.Status.ShouldBe(AccountStatus.Active);
        CodeOf(() => account.WithdrawClosure("alice", Later)).ShouldBe(AccountErrors.NoPendingClosure);
        account.RequestClosure("Paid", "alice", BankAccountBuilder.ZeroBalance(account), false, Later);
        account.WithdrawClosure("alice", Later);
        account.ClosureRequests.Select(r => r.Status).ShouldBe([ClosureRequestStatus.Declined, ClosureRequestStatus.Withdrawn]);
    }

    [Fact]
    public void TheRequester_CannotDecide()
    {
        var account = Requested();
        CodeOf(() => account.ApproveClosure("alice", BankAccountBuilder.ZeroBalance(account), false, Later)).ShouldBe(AccountErrors.MakerCheckerViolation);
        CodeOf(() => account.DeclineClosure("x", "alice", Later)).ShouldBe(AccountErrors.MakerCheckerViolation);
    }
}
