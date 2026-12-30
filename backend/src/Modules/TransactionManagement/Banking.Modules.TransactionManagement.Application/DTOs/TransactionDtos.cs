using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.TransactionManagement.Domain.Transactions;

namespace Banking.Modules.TransactionManagement.Application.DTOs;

/// <remarks>
/// InitiatedBy: Who made the transaction; null for customers, who do not see staff identities.
/// </remarks>
public sealed record TransactionDto(
    Guid TransactionId,
    string Reference,
    string Type,
    string Status,
    string Channel,
    Guid? SourceAccountId,
    string? SourceAccountMasked,
    Guid? DestinationAccountId,
    string? DestinationAccountMasked,
    decimal Amount,
    string Currency,
    decimal DestinationAmount,
    string DestinationCurrency,
    string? Description,
    string? InitiatedBy,
    DateTimeOffset InitiatedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? FailureCode,
    string? FailureReason)
{
    internal static TransactionDto From(FinancialTransaction t, UserAccessScope scope) => new(
        t.Id, t.Reference, t.Type.ToString(), t.Status.ToString(), t.Channel.ToString(),
        t.SourceAccountId, t.SourceAccountMasked, t.DestinationAccountId, t.DestinationAccountMasked,
        t.Amount, t.Currency, t.DestinationAmount, t.DestinationCurrency, t.Description,
        scope.CustomerId is null ? t.InitiatedBy : null, t.InitiatedAtUtc, t.CompletedAtUtc, t.FailureCode, t.FailureReason);
}

/// <summary>Outcome of a deposit, withdrawal, transfer or reversal.</summary>
/// <param name="Transaction">The completed transaction.</param>
/// <param name="Replayed">True when the idempotency key was used before and this is the original result.</param>
public sealed record TransactionResult(TransactionDto Transaction, bool Replayed) : IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => Transaction.TransactionId.ToString();
}

/// <remarks>
/// LedgerEntries: Null unless the caller may read the ledger.
/// Reversal: Set on a reversed transaction and on the reversal itself.
/// AuditTrail: Null unless the caller may read the audit trail.
/// CanReverse: Whether this caller could reverse the transaction now.
/// </remarks>
public sealed record TransactionDetailsDto(
    TransactionDto Transaction,
    IReadOnlyList<TransactionLedgerEntryDto>? LedgerEntries,
    TransactionReversalDto? Reversal,
    IReadOnlyList<TransactionAuditDto>? AuditTrail,
    bool CanReverse);

/// <remarks>
/// Account: Masked account number, or the code of the bank's internal account.
/// </remarks>
public sealed record TransactionLedgerEntryDto(
    Guid EntryId, int LineNumber, string Account, string Direction, decimal Amount, string Currency, decimal? BalanceAfter, string Description, DateTimeOffset PostedAtUtc);

/// <remarks>
/// ReversedBy: Null for customers.
/// </remarks>
public sealed record TransactionReversalDto(
    Guid OriginalTransactionId, string OriginalReference, Guid ReversalTransactionId, string ReversalReference, string Reason, string? ReversedBy, DateTimeOffset ReversedAtUtc);

public sealed record TransactionAuditDto(string Action, string Actor, string? Details, string? CorrelationId, DateTimeOffset OccurredAtUtc);

public sealed record TransactionLimitDto(string Type, string Currency, decimal PerTransaction, decimal Daily, string UpdatedBy, DateTimeOffset UpdatedAtUtc) : IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => $"{Type}:{Currency}";
}

/// <summary>Amounts are never added across currencies. Totals count completed transactions; reversed ones are excluded.</summary>
public sealed record TransactionSummaryDto(
    DateOnly From,
    DateOnly To,
    int TotalCount,
    int SuccessfulCount,
    int FailedCount,
    int ReversedCount,
    IReadOnlyDictionary<string, int> CountByStatus,
    IReadOnlyList<CurrencySummaryDto> Currencies,
    IReadOnlyList<DailySummaryDto> ByDate);

/// <summary>Money in and out over a calendar month, quarter or year. Currencies are never added together.</summary>
/// <param name="Period">Month, Quarter or Year.</param>
/// <param name="From">First UTC day.</param>
/// <param name="To">Last UTC day, also when it lies in the future.</param>
/// <param name="Currencies">Totals per currency.</param>
/// <param name="Buckets">Per day for a month, per month for a quarter or year. Empty buckets are left out.</param>
public sealed record MoneyFlowDto(string Period, DateOnly From, DateOnly To, IReadOnlyList<CurrencyFlowDto> Currencies, IReadOnlyList<FlowBucketDto> Buckets);

/// <summary>Credited is money received, debited is money sent or withdrawn, net is the difference.</summary>
public sealed record CurrencyFlowDto(string Currency, AmountCountDto Credited, AmountCountDto Debited, decimal Net);

public sealed record FlowBucketDto(DateOnly Start, string Currency, decimal Credited, decimal Debited);

public sealed record AmountCountDto(int Count, decimal Amount);

public sealed record CurrencySummaryDto(string Currency, AmountCountDto Deposits, AmountCountDto Withdrawals, AmountCountDto Transfers);

public sealed record DailySummaryDto(DateOnly Date, string Currency, decimal Deposits, decimal Withdrawals, decimal Transfers, int Count);
