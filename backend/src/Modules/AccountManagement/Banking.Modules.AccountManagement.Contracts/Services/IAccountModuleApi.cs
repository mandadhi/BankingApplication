namespace Banking.Modules.AccountManagement.Contracts.Services;

/// <summary>
/// Synchronous, in-process contract other modules use when they need an immediate answer about an account
/// (for example Fund Transfer checking that both accounts can transact). Returns a minimal snapshot, never the
/// internal aggregate. Callers are trusted platform modules, so this API does not apply end-user scope; the
/// calling module remains responsible for authorizing its own user-facing operation.
/// </summary>
public interface IAccountModuleApi
{
    Task<AccountStatusSnapshot?> GetAccountStatusAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>Resolves a customer-facing 12-digit account number. Null when no such account exists.</summary>
    Task<AccountStatusSnapshot?> FindByAccountNumberAsync(string accountNumber, CancellationToken cancellationToken);

    /// <summary>Accounts in a lifecycle status (all when <paramref name="status"/> is null). For seeding and back-office jobs.</summary>
    Task<IReadOnlyList<AccountStatusSnapshot>> ListAccountsAsync(string? status, CancellationToken cancellationToken);

    /// <summary>Every account whose primary holder is the customer, any status, oldest first.</summary>
    Task<IReadOnlyList<AccountStatusSnapshot>> ListCustomerAccountsAsync(Guid customerId, CancellationToken cancellationToken);

    /// <summary>Bank-wide counts for dashboards. "Opened" means activated (approved) on or after <paramref name="sinceUtc"/>.</summary>
    Task<AccountStatistics> GetStatisticsAsync(DateTimeOffset sinceUtc, CancellationToken cancellationToken);
}

/// <summary>Minimal account state for other modules.</summary>
/// <param name="AccountId">Internal account identifier.</param>
/// <param name="CustomerId">Owning customer identifier.</param>
/// <param name="Status">One of: PendingApproval, Active, Frozen, Closed, Rejected.</param>
/// <param name="Currency">ISO 4217 currency code.</param>
/// <param name="BranchCode">Servicing branch code.</param>
/// <param name="CanTransact">True only for Active accounts.</param>
public sealed record AccountStatusSnapshot(Guid AccountId, Guid CustomerId, string Status, string Currency, string BranchCode, bool CanTransact)
{
    /// <summary>Account number with all but the last four digits masked.</summary>
    public string MaskedAccountNumber { get; init; } = string.Empty;

    public string AccountTypeCode { get; init; } = string.Empty;
}

/// <param name="Total">All accounts, any status.</param>
/// <param name="ByStatus">Count per lifecycle status name.</param>
/// <param name="OpenedSince">Accounts activated on or after the requested instant.</param>
/// <param name="OpenedSinceByBranch">Same, per branch code.</param>
/// <param name="PendingApproval">Applications waiting for approval.</param>
public sealed record AccountStatistics(
    int Total,
    IReadOnlyDictionary<string, int> ByStatus,
    int OpenedSince,
    IReadOnlyDictionary<string, int> OpenedSinceByBranch,
    int PendingApproval);
