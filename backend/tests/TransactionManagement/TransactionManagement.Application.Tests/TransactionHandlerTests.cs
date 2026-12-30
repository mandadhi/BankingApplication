using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Application.Settings;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.TransactionManagement.Application;
using Banking.Modules.TransactionManagement.Application.Abstractions;
using Banking.Modules.TransactionManagement.Application.Authorization;
using Banking.Modules.TransactionManagement.Application.DTOs;
using Banking.Modules.TransactionManagement.Application.Features.Cash;
using Banking.Modules.TransactionManagement.Application.Features.Limits;
using Banking.Modules.TransactionManagement.Application.Features.Reversals;
using Banking.Modules.TransactionManagement.Application.Features.Summary;
using Banking.Modules.TransactionManagement.Application.Features.Transfers;
using Banking.Modules.TransactionManagement.Application.Services;
using Banking.Modules.TransactionManagement.Domain;
using Banking.Modules.TransactionManagement.Domain.Auditing;
using Banking.Modules.TransactionManagement.Domain.Ledger;
using Banking.Modules.TransactionManagement.Domain.Limits;
using Banking.Modules.TransactionManagement.Domain.Transactions;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;

namespace TransactionManagement.Application.Tests;

public sealed class TransactionHandlerTests
{
    private const string Key = "key-00000001";
    private static readonly Guid Customer = Guid.NewGuid();
    private readonly InMemoryLedger _ledger = new();
    private readonly IAccountModuleApi _accounts = Substitute.For<IAccountModuleApi>();
    private readonly ICurrentUser _user = Substitute.For<ICurrentUser>();
    private readonly IBankSettings _settings = Substitute.For<IBankSettings>();
    private readonly ICorrelationContext _correlation = Substitute.For<ICorrelationContext>();

    public TransactionHandlerTests()
    {
        _settings.GetBooleanAsync(TransactionSettings.OwnTransfersEnabled, Arg.Any<CancellationToken>()).Returns(true);
        _correlation.CorrelationId.Returns("corr-1");
        SignIn("teller", branches: ["BR001"]);
    }

    [Fact]
    public async Task Deposit_PostsMoney_AndWritesAnAuditRow()
    {
        var account = Account();
        var result = await Deposit(account, 100m);

        result.Replayed.ShouldBeFalse();
        result.Transaction.Status.ShouldBe("Completed");
        _ledger.Balance(account).ShouldBe(100m);
        var audit = _ledger.Audit.ShouldHaveSingleItem();
        (audit.Action, audit.Actor, audit.CorrelationId).ShouldBe((TransactionAuditAction.Completed, "teller", "corr-1"));
    }

    [Fact]
    public async Task Deposit_AtAnotherBranch_LooksLikeAMissingAccount()
    {
        var account = Account(branch: "BR002");
        await Should.ThrowAsync<NotFoundException>(() => Deposit(account, 100m));
        _ledger.Transactions.ShouldBeEmpty();
    }

    [Fact]
    public async Task SameKey_SameRequest_ReturnsTheFirstResult()
    {
        var account = Account();
        var first = await Deposit(account, 100m);
        var second = await Deposit(account, 100m);

        second.Replayed.ShouldBeTrue();
        second.Transaction.TransactionId.ShouldBe(first.Transaction.TransactionId);
        _ledger.Balance(account).ShouldBe(100m);
    }

    [Fact]
    public async Task SameKey_DifferentRequest_IsAConflict()
    {
        var account = Account();
        await Deposit(account, 100m);
        (await Should.ThrowAsync<ConflictException>(() => Deposit(account, 101m))).Code.ShouldBe(TransactionErrors.IdempotencyKeyReused);
    }

    [Fact]
    public async Task Withdrawal_WithoutFunds_IsRecordedAsFailed_AndRetryGivesTheSameAnswer()
    {
        var account = Account();
        await Deposit(account, 50m);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            (await Should.ThrowAsync<DomainException>(() => Withdraw(account, 60m, "key-withdraw"))).Code.ShouldBe(TransactionErrors.InsufficientFunds);
        }

        _ledger.Transactions.Count(t => t.Status == TransactionStatus.Failed).ShouldBe(1);
        _ledger.Balance(account).ShouldBe(50m);
        _ledger.Audit.Count(a => a.Action == TransactionAuditAction.Failed).ShouldBe(1);
    }

    [Fact]
    public async Task InactiveAccount_IsRefused()
    {
        var account = Account(active: false);
        (await Should.ThrowAsync<DomainException>(() => Deposit(account, 10m))).Code.ShouldBe(TransactionErrors.AccountNotActive);
    }

    [Fact]
    public async Task Limits_AreEnforced_PerTransactionAndPerDay()
    {
        _ledger.Limits.Single(l => l.Type == TransactionType.Deposit).Change(100m, 150m, "admin", DateTimeOffset.UtcNow);
        var account = Account();
        (await Should.ThrowAsync<DomainException>(() => Deposit(account, 100.01m, "key-a-000001"))).Code.ShouldBe(TransactionErrors.PerTransactionLimitExceeded);
        await Deposit(account, 100m, "key-b-000001");
        (await Should.ThrowAsync<DomainException>(() => Deposit(account, 50.01m, "key-c-000001"))).Code.ShouldBe(TransactionErrors.DailyLimitExceeded);
        await Deposit(account, 50m, "key-d-000001");
    }

    [Fact]
    public async Task Transfer_WorksOnlyBetweenTheCustomersOwnAccounts()
    {
        var (mine, mineToo, theirs) = (Account(), Account(), Account(customer: Guid.NewGuid()));
        await Deposit(mine, 100m);
        SignIn("customer", customer: Customer);

        await Transfer(mine, mineToo, 40m, "key-t-000001");
        (_ledger.Balance(mine), _ledger.Balance(mineToo)).ShouldBe((60m, 40m));
        await Should.ThrowAsync<NotFoundException>(() => Transfer(mine, theirs, 1m, "key-t-000002"));
        await Should.ThrowAsync<NotFoundException>(() => Transfer(theirs, mine, 1m, "key-t-000003"));
    }

    [Fact]
    public async Task Transfer_NeedsTheSameCurrency_AndTheFeatureSwitchedOn()
    {
        var (usd, eur) = (Account(), Account(currency: "EUR"));
        SignIn("customer", customer: Customer);
        (await Should.ThrowAsync<DomainException>(() => Transfer(usd, eur, 1m, Key))).Code.ShouldBe(TransactionErrors.CurrencyMismatch);

        _settings.GetBooleanAsync(TransactionSettings.OwnTransfersEnabled, Arg.Any<CancellationToken>()).Returns(false);
        (await Should.ThrowAsync<DomainException>(() => Transfer(usd, eur, 1m, Key))).Code.ShouldBe(TransactionErrors.TransfersDisabled);
    }

    [Fact]
    public async Task Reversal_RestoresTheBalance_AndHappensOnce()
    {
        var account = Account();
        var deposit = await Deposit(account, 100m);
        SignIn("manager", branches: ["BR001"]);

        (await Reverse(deposit)).Transaction.Type.ShouldBe("Reversal");
        _ledger.Balance(account).ShouldBe(0m);
        (await Should.ThrowAsync<ConflictException>(() => Reverse(deposit))).Code.ShouldBe(TransactionErrors.AlreadyReversed);
    }

    [Fact]
    public async Task Reversal_IsRefused_ForTheMaker_AndForOtherBranches()
    {
        var deposit = await Deposit(Account(), 100m);
        (await Should.ThrowAsync<DomainException>(() => Reverse(deposit))).Code.ShouldBe(TransactionErrors.MakerCheckerViolation);
        SignIn("manager-2", branches: ["BR002"]);
        await Should.ThrowAsync<NotFoundException>(() => Reverse(deposit));
    }

    [Fact]
    public async Task ChangingALimit_IsAudited_WithOldAndNewValues()
    {
        SignIn("admin");
        var handler = new ChangeTransactionLimitHandler(_user, _ledger, _ledger, _correlation, TimeProvider.System);
        await handler.Handle(new ChangeTransactionLimitCommand(TransactionType.Transfer, "USD", 10m, 20m), CancellationToken.None);
        var audit = _ledger.Audit.ShouldHaveSingleItem();
        audit.Actor.ShouldBe("admin");
        audit.Details!.ShouldContain("50000.00 to 10.00");
    }

    [Theory]
    [InlineData(0, "USD", Key)]
    [InlineData(1.234, "USD", Key)]
    [InlineData(1, "usd", Key)]
    [InlineData(1, "USD", null)]
    [InlineData(1, "USD", "short")]
    [InlineData(1, "USD", "has spaces in it")]
    public void InvalidDeposits_FailValidation(double amount, string currency, string? key) =>
        new DepositValidator().Validate(new DepositCommand(Guid.NewGuid(), (decimal)amount, currency, null, key)).IsValid.ShouldBeFalse();

    [Fact]
    public void Transfer_ToTheSameAccount_FailsValidation()
    {
        var id = Guid.NewGuid();
        new TransferValidator().Validate(new TransferCommand(id, id, 1m, "USD", null, Key)).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Summary_PeriodIsBounded()
    {
        var day = new DateOnly(2026, 1, 1);
        var validator = new GetTransactionSummaryValidator();
        validator.Validate(new GetTransactionSummaryQuery(day, day.AddDays(365), null)).IsValid.ShouldBeTrue();
        validator.Validate(new GetTransactionSummaryQuery(day, day.AddDays(366), null)).IsValid.ShouldBeFalse();
        validator.Validate(new GetTransactionSummaryQuery(day, day.AddDays(-1), null)).IsValid.ShouldBeFalse();
        validator.Validate(new GetTransactionSummaryQuery(day, null, null)).IsValid.ShouldBeFalse();
        validator.Validate(new GetTransactionSummaryQuery(null, null, null)).IsValid.ShouldBeTrue();
    }

    [Theory]
    [InlineData(TransactionPermissions.PostCash, "BranchManager,Teller")]
    [InlineData(TransactionPermissions.Transfer, "Customer")]
    [InlineData(TransactionPermissions.Reverse, "BranchManager")]
    [InlineData(TransactionPermissions.ManageLimits, "BankAdmin")]
    [InlineData(TransactionPermissions.ReadLedger, "Auditor,BankAdmin,BranchManager,Teller")]
    [InlineData(TransactionPermissions.ReadAudit, "Auditor,BankAdmin,BranchManager")]
    public void Grants(string permission, string roles) =>
        string.Join(',', new TransactionPermissionProvider().GetGrants().Where(g => g.Permission == permission).Select(g => g.Role).Order(StringComparer.Ordinal)).ShouldBe(roles);

    private TransactionProcessor Processor => new(_ledger, _ledger, _accounts, TimeProvider.System, NullLogger<TransactionProcessor>.Instance);

    private MoneyMovement Money => new(_ledger, Processor, _user, _correlation);

    private Task<TransactionResult> Deposit(Guid account, decimal amount, string key = Key) =>
        new DepositHandler(_user, _accounts, Money).Handle(new DepositCommand(account, amount, "USD", null, key), CancellationToken.None);

    private Task<TransactionResult> Withdraw(Guid account, decimal amount, string key) =>
        new WithdrawHandler(_user, _accounts, Money).Handle(new WithdrawCommand(account, amount, "USD", null, key), CancellationToken.None);

    private Task<TransactionResult> Transfer(Guid from, Guid to, decimal amount, string key) =>
        new TransferHandler(_user, _accounts, _settings, Money).Handle(new TransferCommand(from, to, amount, "USD", null, key), CancellationToken.None);

    private Task<TransactionResult> Reverse(TransactionResult original) =>
        new ReverseTransactionHandler(_user, _ledger, Processor, _correlation).Handle(new ReverseTransactionCommand(original.Transaction.TransactionId, "mistake"), CancellationToken.None);

    private Guid Account(string branch = "BR001", string currency = "USD", bool active = true, Guid? customer = null)
    {
        var id = Guid.NewGuid();
        _accounts.GetAccountStatusAsync(id, Arg.Any<CancellationToken>())
            .Returns(new AccountStatusSnapshot(id, customer ?? Customer, active ? "Active" : "Frozen", currency, branch, active) { MaskedAccountNumber = "********1234" });
        return id;
    }

    private void SignIn(string subject, Guid? customer = null, params string[] branches)
    {
        _user.SubjectId.Returns(subject);
        _user.GetAccessScopeAsync(Arg.Any<CancellationToken>())
            .Returns(Scope(customer, branches));
    }

    private static UserAccessScope Scope(Guid? customer, string[] branches) => new(false, customer, branches.ToHashSet());
}

/// <summary>Keeps state in memory. Locking and transactions are covered by the integration tests on SQL Server.</summary>
internal sealed class InMemoryLedger : ITransactionStore, ITransactionUnitOfWork
{
    private readonly Dictionary<Guid, LedgerAccount> _accounts = [];

    public List<FinancialTransaction> Transactions { get; } = [];

    public List<TransactionAuditLog> Audit { get; } = [];

    public List<TransactionLimit> Limits { get; } =
    [
        new(TransactionType.Deposit, "USD", 1_000_000m, 5_000_000m, "system", DateTimeOffset.UtcNow),
        new(TransactionType.Withdrawal, "USD", 1_000_000m, 2_000_000m, "system", DateTimeOffset.UtcNow),
        new(TransactionType.Transfer, "USD", 50_000m, 50_000m, "system", DateTimeOffset.UtcNow),
    ];

    public decimal Balance(Guid id) => _accounts[id].AvailableBalance;

    public Task<IReadOnlyDictionary<Guid, LedgerAccount>> LockAccountsAsync(IEnumerable<AccountParty> parties, DateTimeOffset nowUtc, CancellationToken cancellationToken)
    {
        foreach (var p in parties)
        {
            _accounts.TryAdd(p.AccountId, LedgerAccount.OpenForCustomer(p.AccountId, p.Currency, p.BranchCode, nowUtc));
        }

        return Task.FromResult<IReadOnlyDictionary<Guid, LedgerAccount>>(_accounts);
    }

    public Task<FinancialTransaction?> GetAsync(Guid transactionId, CancellationToken cancellationToken) =>
        Task.FromResult(Transactions.SingleOrDefault(t => t.Id == transactionId));

    public Task<FinancialTransaction?> FindByIdempotencyKeyAsync(string initiatedBy, string key, CancellationToken cancellationToken) =>
        Task.FromResult(Transactions.SingleOrDefault(t => t.InitiatedBy == initiatedBy && t.IdempotencyKey == key));

    public Task<FinancialTransaction?> FindByExternalIdAsync(Guid externalId, TransactionType type, CancellationToken cancellationToken) =>
        Task.FromResult(Transactions.SingleOrDefault(t => t.ExternalId == externalId && t.Type == type));

    public Task<TransactionLimit?> GetLimitAsync(TransactionType type, string currency, CancellationToken cancellationToken) =>
        Task.FromResult(Limits.SingleOrDefault(l => l.Type == type && l.Currency == currency));

    public Task<decimal> SumUsedAsync(Guid accountId, TransactionType limitType, DateTimeOffset sinceUtc, CancellationToken cancellationToken) =>
        Task.FromResult(Transactions
            .Where(t => t.Status == TransactionStatus.Completed && t.Type == limitType && (t.SourceAccountId ?? t.DestinationAccountId) == accountId)
            .Sum(t => t.Amount));

    public void Add(FinancialTransaction transaction) => Transactions.Add(transaction);

    public void Add(TransactionReversal reversal)
    {
    }

    public void Add(TransactionAuditLog entry) => Audit.Add(entry);

    public Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken) => work(cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
