using System.Data.Common;

namespace Banking.Modules.TransactionManagement.Contracts.Services;

/// <summary>
/// The only way another module moves money. The posting joins the caller's open database transaction, so the
/// caller's own record and the ledger commit together or not at all. The caller authorizes the operation; this
/// module enforces account status, balance, currency and limits.
/// </summary>
public interface ILedgerPostingApi
{
    /// <summary>Posts a completed transaction, or throws a domain exception (see <see cref="LedgerPostingErrors"/>) having written nothing.</summary>
    Task<LedgerPostingReceipt> PostAsync(LedgerPostingRequest request, DbTransaction transaction, CancellationToken cancellationToken);
}

public enum LedgerPostingKind
{
    CashDeposit = 1,
    CashWithdrawal = 2,
    InternalTransfer = 3,
    InterbankTransfer = 4,

    /// <summary>Gives back an interbank transfer, identified by its <see cref="LedgerPostingRequest.ExternalId"/>.</summary>
    InterbankReturn = 5,
}

/// <param name="Kind">What is being posted.</param>
/// <param name="SourceAccountId">Account debited; null for deposits.</param>
/// <param name="DestinationAccountId">Account credited; null for withdrawals and interbank transfers.</param>
/// <param name="Amount">Amount debited, in <paramref name="Currency"/>.</param>
/// <param name="Currency">Currency of the source account (or of the only account).</param>
/// <param name="Actor">Subject identifier of the person or process responsible.</param>
public sealed record LedgerPostingRequest(
    LedgerPostingKind Kind,
    Guid? SourceAccountId,
    Guid? DestinationAccountId,
    decimal Amount,
    string Currency,
    string Actor)
{
    public decimal DestinationAmount { get; init; } = Amount;

    public string DestinationCurrency { get; init; } = Currency;

    public string? Description { get; init; }

    public string? DebitText { get; init; }

    public string? CreditText { get; init; }

    /// <summary>The caller's own record. A record can be posted once per kind.</summary>
    public Guid? ExternalId { get; init; }

    /// <summary>True when the limits were already checked at submission and an employee then approved the transfer.</summary>
    public bool LimitsAlreadyChecked { get; init; }
}

public sealed record LedgerPostingReceipt(Guid TransactionId, string Reference, IReadOnlyList<StatementEntry> CustomerEntries);

/// <summary>Codes of the domain exceptions a posting can throw.</summary>
public static class LedgerPostingErrors
{
    public const string InsufficientFunds = "transaction.insufficient_funds";
    public const string AccountNotActive = "transaction.account_not_active";
    public const string PerTransactionLimitExceeded = "transaction.limit_exceeded";
    public const string DailyLimitExceeded = "transaction.daily_limit_exceeded";
}
