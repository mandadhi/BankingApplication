using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Domain.Accounts.Events;
using Banking.Modules.AccountManagement.Domain.AccountTypes;
using Banking.Modules.AccountManagement.Domain.Common;

namespace Banking.Modules.AccountManagement.Domain.Accounts;

/// <summary>
/// Aggregate root for a customer's bank account. Owns the lifecycle state machine and its history.
/// Does not hold a balance: balances belong to the future Ledger module and are read through a contract.
/// </summary>
public sealed class BankAccount : AggregateRoot<AccountId>
{
    public const int MaxReasonLength = 500;
    public const int MaxActorLength = 200;

    private readonly List<AccountStatusHistory> _statusHistory = [];
    private readonly List<AccountClosureRequest> _closureRequests = [];

    private BankAccount()
    {
    }

    private BankAccount(AccountId id)
        : base(id)
    {
    }

    public AccountIdentifier AccountNumber { get; private set; } = null!;

    public CustomerId CustomerId { get; private set; }

    public string AccountTypeCode { get; private set; } = string.Empty;

    public Currency Currency { get; private set; } = null!;

    public BranchReference Branch { get; private set; } = null!;

    public AccountStatus Status { get; private set; }

    /// <summary>Subject id of the staff member who requested the account (the "maker").</summary>
    public string RequestedBy { get; private set; } = string.Empty;

    public DateTimeOffset RequestedAtUtc { get; private set; }

    public DateTimeOffset? ActivatedAtUtc { get; private set; }

    public DateTimeOffset? ClosedAtUtc { get; private set; }

    public DateTimeOffset LastModifiedAtUtc { get; private set; }

    public IReadOnlyCollection<AccountStatusHistory> StatusHistory => _statusHistory.AsReadOnly();

    public IReadOnlyCollection<AccountClosureRequest> ClosureRequests => _closureRequests.AsReadOnly();

    /// <summary>Opens an account request. It stays in <see cref="AccountStatus.PendingApproval"/> until a different user approves it.</summary>
    public static BankAccount Open(
        AccountId id,
        AccountIdentifier accountNumber,
        CustomerId customerId,
        AccountType accountType,
        Currency currency,
        BranchReference branch,
        string requestedBy,
        DateTimeOffset nowUtc)
    {
        if (!accountType.IsActive)
        {
            throw new DomainException(AccountErrors.AccountTypeInactive, $"Account type '{accountType.Id}' is not available for new accounts.");
        }

        Guard.Utc(nowUtc, nameof(nowUtc));
        var account = new BankAccount(id)
        {
            AccountNumber = accountNumber,
            CustomerId = customerId,
            AccountTypeCode = accountType.Id,
            Currency = currency,
            Branch = branch,
            Status = AccountStatus.PendingApproval,
            RequestedBy = RequireActor(requestedBy),
            RequestedAtUtc = nowUtc,
            LastModifiedAtUtc = nowUtc,
        };

        account._statusHistory.Add(new AccountStatusHistory(id, null, AccountStatus.PendingApproval, null, account.RequestedBy, nowUtc));
        account.Raise(new AccountOpenedDomainEvent(id, customerId, accountType.Id, currency, branch, nowUtc));
        return account;
    }

    /// <summary>Approves a pending account. Four-eyes rule: the approver must not be the requester.</summary>
    public void Activate(string approvedBy, DateTimeOffset nowUtc)
    {
        var actor = RequireActor(approvedBy);
        if (string.Equals(actor, RequestedBy, StringComparison.Ordinal))
        {
            throw new DomainException(AccountErrors.MakerCheckerViolation, "An account must be approved by a different user than the one who requested it.");
        }

        TransitionTo(AccountStatus.Active, null, actor, nowUtc);
        ActivatedAtUtc = nowUtc;
        Raise(new AccountActivatedDomainEvent(Id, CustomerId, nowUtc) { ActedBy = actor, BranchCode = Branch.Code });
    }

    public void Reject(string reason, string rejectedBy, DateTimeOffset nowUtc)
    {
        var actor = RequireActor(rejectedBy);
        TransitionTo(AccountStatus.Rejected, RequireReason(reason), actor, nowUtc);
        Raise(new AccountRejectedDomainEvent(Id, CustomerId, nowUtc) { ActedBy = actor, BranchCode = Branch.Code });
    }

    public void Freeze(string reason, string frozenBy, DateTimeOffset nowUtc)
    {
        TransitionTo(AccountStatus.Frozen, RequireReason(reason), RequireActor(frozenBy), nowUtc);
        Raise(new AccountFrozenDomainEvent(Id, CustomerId, nowUtc));
    }

    public void Unfreeze(string reason, string unfrozenBy, DateTimeOffset nowUtc)
    {
        if (Status != AccountStatus.Frozen)
        {
            throw InvalidTransition(AccountStatus.Active);
        }

        TransitionTo(AccountStatus.Active, RequireReason(reason), RequireActor(unfrozenBy), nowUtc);
        Raise(new AccountUnfrozenDomainEvent(Id, CustomerId, nowUtc));
    }

    /// <summary>Closes the account. Requires a current balance reference showing a zero ledger balance.</summary>
    public void Close(string reason, string closedBy, AccountBalanceReference balance, DateTimeOffset nowUtc)
    {
        if (balance.AccountId != Id)
        {
            throw new DomainException(AccountErrors.BalanceMismatch, "The balance reference belongs to a different account.");
        }

        if (balance.LedgerBalance.Currency != Currency)
        {
            throw new DomainException(AccountErrors.BalanceMismatch, "The balance reference is in a different currency.");
        }

        EnsureEmpty(balance);
        TransitionTo(AccountStatus.Closed, RequireReason(reason), RequireActor(closedBy), nowUtc);
        ClosedAtUtc = nowUtc;
        Raise(new AccountClosedDomainEvent(Id, CustomerId, nowUtc));
    }

    /// <summary>The customer asks the bank to close the account. It stays usable until a manager approves.</summary>
    public void RequestClosure(string reason, string requestedBy, AccountBalanceReference balance, bool hasUnsettledTransfers, DateTimeOffset nowUtc)
    {
        Guard.Utc(nowUtc, nameof(nowUtc));
        if (Status != AccountStatus.Active)
        {
            throw new DomainException(AccountErrors.ClosureNotAvailable, "Only an active account can be closed online. Contact your branch.");
        }

        if (_closureRequests.Any(r => r.Status == ClosureRequestStatus.Pending))
        {
            throw new DomainException(AccountErrors.ClosureAlreadyRequested, "You already asked to close this account. Your branch is reviewing the request.");
        }

        EnsureEmpty(balance);
        EnsureSettled(hasUnsettledTransfers);
        _closureRequests.Add(new AccountClosureRequest(Id, RequireReason(reason), RequireActor(requestedBy), nowUtc));
        LastModifiedAtUtc = nowUtc;
    }

    /// <summary>The customer changed their mind before the bank decided.</summary>
    public void WithdrawClosure(string withdrawnBy, DateTimeOffset nowUtc) =>
        DecideClosure(ClosureRequestStatus.Withdrawn, RequireActor(withdrawnBy), null, nowUtc);

    /// <summary>
    /// Closes the account as the customer asked. Four-eyes rule: not by whoever made the request. The balance and
    /// open transfers are checked again, because the account stayed usable in the meantime.
    /// </summary>
    public void ApproveClosure(string approvedBy, AccountBalanceReference balance, bool hasUnsettledTransfers, DateTimeOffset nowUtc)
    {
        var request = PendingClosure();
        var actor = RequireActor(approvedBy);
        EnsureNotRequester(request, actor);
        EnsureSettled(hasUnsettledTransfers);
        Close(request.Reason, actor, balance, nowUtc);
        request.Decide(ClosureRequestStatus.Approved, actor, null, nowUtc);
    }

    public void DeclineClosure(string reason, string declinedBy, DateTimeOffset nowUtc)
    {
        var actor = RequireActor(declinedBy);
        EnsureNotRequester(PendingClosure(), actor);
        DecideClosure(ClosureRequestStatus.Declined, actor, RequireReason(reason), nowUtc);
        Raise(new AccountClosureDeclinedDomainEvent(Id, CustomerId, nowUtc));
    }

    private void DecideClosure(ClosureRequestStatus outcome, string actor, string? reason, DateTimeOffset nowUtc)
    {
        Guard.Utc(nowUtc, nameof(nowUtc));
        PendingClosure().Decide(outcome, actor, reason, nowUtc);

        // Also touches the account row, so two people deciding at once conflict on its row version.
        LastModifiedAtUtc = nowUtc;
    }

    private AccountClosureRequest PendingClosure() =>
        _closureRequests.SingleOrDefault(r => r.Status == ClosureRequestStatus.Pending)
        ?? throw new DomainException(AccountErrors.NoPendingClosure, "There is no closure request waiting for this account.");

    private static void EnsureNotRequester(AccountClosureRequest request, string actor)
    {
        if (string.Equals(actor, request.RequestedBy, StringComparison.Ordinal))
        {
            throw new DomainException(AccountErrors.MakerCheckerViolation, "A closure must be decided by a different user than the one who requested it.");
        }
    }

    private static void EnsureEmpty(AccountBalanceReference balance)
    {
        if (!balance.LedgerBalance.IsZero)
        {
            throw new DomainException(AccountErrors.NonZeroBalance, "Move or withdraw the remaining money first. An account can only be closed when its balance is zero.");
        }
    }

    private static void EnsureSettled(bool hasUnsettledTransfers)
    {
        if (hasUnsettledTransfers)
        {
            throw new DomainException(AccountErrors.UnsettledTransfers, "A transfer on this account is still in progress. Try again once it has finished.");
        }
    }

    private void TransitionTo(AccountStatus target, string? reason, string actor, DateTimeOffset nowUtc)
    {
        Guard.Utc(nowUtc, nameof(nowUtc));
        if (!AccountStatusRules.CanTransition(Status, target))
        {
            throw InvalidTransition(target);
        }

        _statusHistory.Add(new AccountStatusHistory(Id, Status, target, reason, actor, nowUtc));
        Status = target;
        LastModifiedAtUtc = nowUtc;
    }

    private DomainException InvalidTransition(AccountStatus target) =>
        new(AccountErrors.InvalidStatusTransition, $"An account cannot move from {Status} to {target}.");

    private static string RequireActor(string actor)
    {
        Guard.NotNullOrWhiteSpace(actor, AccountErrors.ActorRequired, "The acting user is required.");
        return actor.Length > MaxActorLength
            ? throw new DomainException(AccountErrors.ActorRequired, "The acting user identifier is too long.")
            : actor;
    }

    private static string RequireReason(string reason)
    {
        Guard.NotNullOrWhiteSpace(reason, AccountErrors.ReasonRequired, "A reason is required for this status change.");
        var trimmed = reason.Trim();
        return trimmed.Length > MaxReasonLength
            ? throw new DomainException(AccountErrors.ReasonRequired, $"Reason must be at most {MaxReasonLength} characters.")
            : trimmed;
    }
}

/// <summary>Stable error codes surfaced to API clients.</summary>
public static class AccountErrors
{
    public const string InvalidStatusTransition = "account.invalid_status_transition";
    public const string MakerCheckerViolation = "account.maker_checker_violation";
    public const string NonZeroBalance = "account.non_zero_balance";
    public const string BalanceMismatch = "account.balance_reference_mismatch";
    public const string AccountTypeInactive = "account.account_type_inactive";
    public const string AccountTypeNotFound = "account.account_type_not_found";
    public const string CustomerNotEligible = "account.customer_not_eligible";
    public const string ReasonRequired = "account.reason_required";
    public const string ActorRequired = "account.actor_required";
    public const string TooManyPendingApplications = "account.too_many_pending_applications";
    public const string ApplicationsClosed = "account.applications_closed";
    public const string ClosureNotAvailable = "account.closure_not_available";
    public const string ClosureAlreadyRequested = "account.closure_already_requested";
    public const string NoPendingClosure = "account.no_pending_closure";
    public const string UnsettledTransfers = "account.unsettled_transfers";
}
