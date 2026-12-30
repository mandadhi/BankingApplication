using Banking.BuildingBlocks.Domain;
using Banking.Modules.TransactionManagement.Domain.Transactions;

namespace Banking.Modules.TransactionManagement.Domain.Limits;

/// <summary>
/// The most one account can move with one kind of transaction, in one currency: per transaction and per UTC day.
/// The transfer limit covers every outgoing transfer, including those sent through Fund Transfer.
/// </summary>
public sealed class TransactionLimit
{
    public static readonly IReadOnlyList<TransactionType> LimitedTypes = [TransactionType.Deposit, TransactionType.Withdrawal, TransactionType.Transfer];

    private TransactionLimit()
    {
    }

    public TransactionLimit(TransactionType type, string currency, decimal perTransaction, decimal daily, string updatedBy, DateTimeOffset updatedAtUtc)
    {
        Type = type;
        Currency = currency;
        Change(perTransaction, daily, updatedBy, updatedAtUtc);
    }

    public TransactionType Type { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public decimal PerTransaction { get; private set; }

    public decimal Daily { get; private set; }

    public string UpdatedBy { get; private set; } = string.Empty;

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    /// <summary>The limit that applies to a type of transaction, or null when it has none.</summary>
    public static TransactionType? TypeFor(TransactionType type) => type switch
    {
        TransactionType.Deposit or TransactionType.Withdrawal or TransactionType.Transfer => type,
        TransactionType.InterbankTransfer => TransactionType.Transfer,
        _ => null,
    };

    public void Change(decimal perTransaction, decimal daily, string updatedBy, DateTimeOffset nowUtc)
    {
        if (!MoneyRules.IsValid(perTransaction) || !MoneyRules.IsValid(daily) || perTransaction > daily)
        {
            throw new DomainException(TransactionErrors.InvalidLimit, "Limits must be greater than zero, and one transaction cannot exceed the daily limit.");
        }

        PerTransaction = perTransaction;
        Daily = daily;
        UpdatedBy = updatedBy;
        UpdatedAtUtc = nowUtc;
    }

    /// <summary>The rule an amount breaks, or null when it is within both limits.</summary>
    public (string Code, string Message)? Check(decimal amount, decimal usedToday)
    {
        if (amount > PerTransaction)
        {
            return (TransactionErrors.PerTransactionLimitExceeded, $"The limit for one {Type.ToString().ToLowerInvariant()} is {PerTransaction:N2} {Currency}.");
        }

        return usedToday + amount > Daily
            ? (TransactionErrors.DailyLimitExceeded, $"This would exceed the daily {Type.ToString().ToLowerInvariant()} limit of {Daily:N2} {Currency}. {Math.Max(0m, Daily - usedToday):N2} is left today.")
            : null;
    }
}
