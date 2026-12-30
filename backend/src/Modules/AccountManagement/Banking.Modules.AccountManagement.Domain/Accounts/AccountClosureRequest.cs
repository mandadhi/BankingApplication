namespace Banking.Modules.AccountManagement.Domain.Accounts;

/// <summary>Persisted values; never renumber. Every state except Pending is final.</summary>
public enum ClosureRequestStatus
{
    Pending = 1,
    Approved = 2,
    Declined = 3,
    Withdrawn = 4,
}

/// <summary>
/// A customer's request to close their account, and what the bank decided. Part of the <see cref="BankAccount"/>
/// aggregate, which allows one pending request at a time.
/// </summary>
public sealed class AccountClosureRequest
{
    private AccountClosureRequest()
    {
    }

    internal AccountClosureRequest(AccountId accountId, string reason, string requestedBy, DateTimeOffset requestedAtUtc)
    {
        Id = Guid.CreateVersion7();
        AccountId = accountId;
        Status = ClosureRequestStatus.Pending;
        Reason = reason;
        RequestedBy = requestedBy;
        RequestedAtUtc = requestedAtUtc;
    }

    public Guid Id { get; private set; }

    public AccountId AccountId { get; private set; }

    public ClosureRequestStatus Status { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public string RequestedBy { get; private set; } = string.Empty;

    public DateTimeOffset RequestedAtUtc { get; private set; }

    /// <summary>Who approved, declined or withdrew the request.</summary>
    public string? DecidedBy { get; private set; }

    public DateTimeOffset? DecidedAtUtc { get; private set; }

    /// <summary>Why the bank declined. The customer sees it.</summary>
    public string? DecisionReason { get; private set; }

    internal void Decide(ClosureRequestStatus outcome, string decidedBy, string? reason, DateTimeOffset nowUtc)
    {
        Status = outcome;
        DecidedBy = decidedBy;
        DecisionReason = reason;
        DecidedAtUtc = nowUtc;
    }
}
