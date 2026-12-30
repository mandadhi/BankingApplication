namespace Banking.Modules.AccountManagement.Domain.Accounts;

/// <summary>Immutable record of one lifecycle transition. Part of the <see cref="BankAccount"/> aggregate.</summary>
public sealed class AccountStatusHistory
{
    private AccountStatusHistory()
    {
    }

    internal AccountStatusHistory(AccountId accountId, AccountStatus? fromStatus, AccountStatus toStatus, string? reason, string changedBy, DateTimeOffset changedAtUtc)
    {
        Id = Guid.CreateVersion7();
        AccountId = accountId;
        FromStatus = fromStatus;
        ToStatus = toStatus;
        Reason = reason;
        ChangedBy = changedBy;
        ChangedAtUtc = changedAtUtc;
    }

    public Guid Id { get; private set; }

    public AccountId AccountId { get; private set; }

    public AccountStatus? FromStatus { get; private set; }

    public AccountStatus ToStatus { get; private set; }

    public string? Reason { get; private set; }

    public string ChangedBy { get; private set; } = string.Empty;

    public DateTimeOffset ChangedAtUtc { get; private set; }
}
