namespace Banking.Modules.TransactionManagement.Contracts.Services;

/// <summary>
/// Read side of Transaction Management for other modules. This module owns the ledger, the only source of balances.
/// No end-user scope is applied; callers authorize their own operations.
/// </summary>
public interface ITransactionModuleApi
{
    /// <summary>Current balance; null when nothing was ever posted to the account (balance zero).</summary>
    Task<AccountBalanceSnapshot?> GetBalanceAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>The outgoing-transfer limits that apply to an account today, and how much of them is used.</summary>
    Task<TransferAllowance> GetTransferAllowanceAsync(Guid accountId, string currency, CancellationToken cancellationToken);

    /// <summary>An account's entries, newest first.</summary>
    Task<StatementPage> ListStatementAsync(Guid accountId, int page, int pageSize, CancellationToken cancellationToken);

    /// <summary>Completed customer transactions since an instant, per branch of the account that initiated them.</summary>
    Task<IReadOnlyDictionary<string, int>> CountTransactionsByBranchAsync(DateTimeOffset sinceUtc, CancellationToken cancellationToken);
}

public sealed record AccountBalanceSnapshot(Guid AccountId, string Currency, decimal Balance, DateTimeOffset AsOfUtc);

public sealed record TransferAllowance(decimal PerTransaction, decimal Daily, decimal UsedToday);

public sealed record StatementPage(IReadOnlyList<StatementEntry> Items, int TotalCount);

/// <remarks>
/// Kind: OpeningBalance, Deposit, Withdrawal, TransferIn, TransferOut, InterbankOut, InterbankReturn or Reversal.
/// Amount: Signed: credits positive, debits negative.
/// ExternalId: The Fund Transfer transfer behind the entry, if any.
/// </remarks>
public sealed record StatementEntry(
    Guid EntryId,
    Guid AccountId,
    string Kind,
    decimal Amount,
    string Currency,
    decimal BalanceAfter,
    string Description,
    Guid? ExternalId,
    DateTimeOffset PostedAtUtc);
