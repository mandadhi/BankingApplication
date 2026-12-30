using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.TransactionManagement.Domain.Ledger;

/// <summary>A planned entry: not yet posted. A transaction posts a balanced set of lines or nothing.</summary>
public sealed record PostingLine
{
    private PostingLine(Guid ledgerAccountId, LedgerAccount? customerAccount, EntryDirection direction, decimal amount, string currency, string description)
    {
        LedgerAccountId = ledgerAccountId;
        CustomerAccount = customerAccount;
        Direction = direction;
        Amount = MoneyRules.Require(amount);
        Currency = currency;
        Description = description;
    }

    public Guid LedgerAccountId { get; }

    /// <summary>Set when the line changes a customer's balance.</summary>
    public LedgerAccount? CustomerAccount { get; }

    public EntryDirection Direction { get; }

    public decimal Amount { get; }

    public string Currency { get; }

    public string Description { get; }

    public static PostingLine Customer(LedgerAccount account, EntryDirection direction, decimal amount, string currency, string description) =>
        account.Kind == LedgerAccountKind.Customer && account.Currency == currency
            ? new PostingLine(account.Id, account, direction, amount, currency, description)
            : throw new DomainException(TransactionErrors.CurrencyMismatch, $"This account holds {account.Currency}; it cannot post {currency}.");

    public static PostingLine Internal(InternalAccountRole role, EntryDirection direction, decimal amount, string currency, string description) =>
        new(InternalLedgerAccounts.Get(role, currency).Id, null, direction, amount, currency, description);

    /// <summary>The compensating line for an entry that was already posted.</summary>
    public static PostingLine Compensate(LedgerEntry entry, LedgerAccount? customerAccount, string description)
    {
        var direction = entry.Direction == EntryDirection.Debit ? EntryDirection.Credit : EntryDirection.Debit;
        return new PostingLine(entry.LedgerAccountId, customerAccount, direction, entry.Amount, entry.Currency, description);
    }

    /// <summary>Double entry: at least two lines, and debits equal credits in every currency.</summary>
    public static void EnsureBalanced(IReadOnlyCollection<PostingLine> lines)
    {
        var balanced = lines.Count >= 2 && lines
            .GroupBy(l => l.Currency, StringComparer.Ordinal)
            .All(g => g.Sum(l => l.Direction == EntryDirection.Credit ? l.Amount : -l.Amount) == 0m);
        if (!balanced)
        {
            throw new DomainException(TransactionErrors.UnbalancedPosting, "Total debits must equal total credits in every currency.");
        }
    }
}
