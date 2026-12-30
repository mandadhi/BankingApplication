using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.TransactionManagement.Domain.Ledger;

/// <summary>Persisted values; never renumber.</summary>
public enum LedgerAccountKind
{
    Customer = 1,
    Internal = 2,
}

/// <summary>
/// One account of the ledger. For a customer account it shares the identifier of the bank account owned by Account
/// Management and holds the authoritative balance: credits minus debits, never below zero (no overdraft product
/// exists). The balance only changes when a <see cref="Transactions.FinancialTransaction"/> posts to it.
/// </summary>
public sealed class LedgerAccount : Entity<Guid>
{
    private LedgerAccount()
    {
    }

    private LedgerAccount(Guid id)
        : base(id)
    {
    }

    public LedgerAccountKind Kind { get; private set; }

    /// <summary>Set for internal accounts only, for example <c>CASH-USD</c>.</summary>
    public string? Code { get; private set; }

    public string Currency { get; private set; } = string.Empty;

    public string? BranchCode { get; private set; }

    /// <summary>Running balance of a customer account; null for internal accounts (sum their entries instead).</summary>
    public decimal? Balance { get; private set; }

    public DateTimeOffset OpenedAtUtc { get; private set; }

    public DateTimeOffset LastPostedAtUtc { get; private set; }

    public decimal AvailableBalance => Balance ?? 0m;

    public static LedgerAccount OpenForCustomer(Guid accountId, string currency, string branchCode, DateTimeOffset nowUtc)
    {
        Guard.Utc(nowUtc, nameof(nowUtc));
        return new LedgerAccount(accountId)
        {
            Kind = LedgerAccountKind.Customer,
            Currency = Guard.NotNullOrWhiteSpace(currency, TransactionErrors.CurrencyMismatch, "Currency is required."),
            BranchCode = Guard.NotNullOrWhiteSpace(branchCode, "transaction.branch_required", "Branch is required."),
            Balance = 0m,
            OpenedAtUtc = nowUtc,
            LastPostedAtUtc = nowUtc,
        };
    }

    /// <summary>Applies one side of a balanced posting. Only <see cref="Transactions.FinancialTransaction"/> calls this.</summary>
    internal decimal Apply(EntryDirection direction, decimal amount, DateTimeOffset nowUtc)
    {
        var balance = AvailableBalance + (direction == EntryDirection.Credit ? amount : -amount);
        if (balance < 0m)
        {
            throw new DomainException(TransactionErrors.InsufficientFunds, "The account does not have enough funds for this transaction.");
        }

        Balance = balance;
        LastPostedAtUtc = nowUtc;
        return balance;
    }
}
