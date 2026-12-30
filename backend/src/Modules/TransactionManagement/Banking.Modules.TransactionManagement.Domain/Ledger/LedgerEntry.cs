namespace Banking.Modules.TransactionManagement.Domain.Ledger;

/// <summary>
/// From the bank's books, where a customer balance is money the bank owes: a credit increases a customer's balance
/// and a debit reduces it. Persisted values; never renumber.
/// </summary>
public enum EntryDirection
{
    Debit = 1,
    Credit = 2,
}

/// <summary>One immutable side of a posted transaction. Corrections are new, compensating entries.</summary>
public sealed class LedgerEntry
{
    public const int MaxDescriptionLength = 200;

    private LedgerEntry()
    {
    }

    internal LedgerEntry(Guid transactionId, int lineNumber, PostingLine line, decimal? balanceAfter, string postedBy, DateTimeOffset postedAtUtc)
    {
        Id = Guid.CreateVersion7();
        TransactionId = transactionId;
        LineNumber = lineNumber;
        LedgerAccountId = line.LedgerAccountId;
        Direction = line.Direction;
        Amount = line.Amount;
        Currency = line.Currency;
        BalanceAfter = balanceAfter;
        Description = line.Description.Length > MaxDescriptionLength ? line.Description[..MaxDescriptionLength] : line.Description;
        PostedBy = postedBy;
        PostedAtUtc = postedAtUtc;
    }

    public Guid Id { get; private set; }

    public Guid TransactionId { get; private set; }

    public int LineNumber { get; private set; }

    public Guid LedgerAccountId { get; private set; }

    public EntryDirection Direction { get; private set; }

    /// <summary>Always positive; <see cref="Direction"/> carries the sign.</summary>
    public decimal Amount { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    /// <summary>The customer account's balance after this entry; null for the bank's internal accounts.</summary>
    public decimal? BalanceAfter { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public string PostedBy { get; private set; } = string.Empty;

    public DateTimeOffset PostedAtUtc { get; private set; }

    /// <summary>Effect on a customer's balance: positive for credits, negative for debits.</summary>
    public decimal SignedAmount => Direction == EntryDirection.Credit ? Amount : -Amount;
}
