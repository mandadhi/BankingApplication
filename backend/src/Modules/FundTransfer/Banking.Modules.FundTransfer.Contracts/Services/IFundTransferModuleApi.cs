namespace Banking.Modules.FundTransfer.Contracts.Services;

/// <summary>
/// Synchronous contract of the Fund Transfer module. Balances are not here: Transaction Management owns the ledger.
/// No end-user scope is applied; callers authorize their own operations.
/// </summary>
public interface IFundTransferModuleApi
{
    Task<TransferStatistics> GetStatisticsAsync(DateTimeOffset monthStartUtc, DateTimeOffset dayStartUtc, CancellationToken cancellationToken);

    /// <summary>Whether a transfer from or to the account waits for review or clearing. Such a transfer may still move money.</summary>
    Task<bool> HasUnsettledTransfersAsync(Guid accountId, CancellationToken cancellationToken);
}

/// <param name="Today">Transfers initiated since the start of the day.</param>
/// <param name="ThisMonth">Transfers initiated since the start of the month.</param>
/// <param name="PendingReview">Transfers waiting for an employee's review.</param>
/// <param name="FailedOrReturned">Failed or returned transfers this month.</param>
/// <param name="ByType">This month's transfers per type (Internal, Interbank).</param>
/// <param name="VolumeThisMonth">Completed amounts this month, per currency.</param>
/// <param name="TransactionsThisMonthByBranch">Completed transfers and cash transactions this month, per branch of the account.</param>
public sealed record TransferStatistics(
    int Today,
    int ThisMonth,
    int PendingReview,
    int FailedOrReturned,
    IReadOnlyDictionary<string, int> ByType,
    IReadOnlyList<CurrencyAmount> VolumeThisMonth,
    IReadOnlyDictionary<string, int> TransactionsThisMonthByBranch);

public sealed record CurrencyAmount(string Currency, decimal Amount);
