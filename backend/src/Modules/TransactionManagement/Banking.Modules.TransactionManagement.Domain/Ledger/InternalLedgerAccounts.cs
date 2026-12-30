using System.Globalization;
using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.TransactionManagement.Domain.Ledger;

/// <summary>The bank's own side of a posting. Persisted in account codes; never renumber.</summary>
public enum InternalAccountRole
{
    /// <summary>Notes and coins at the counter: debited by deposits, credited by withdrawals.</summary>
    Cash = 1,

    /// <summary>Money on its way to other banks through the clearing network.</summary>
    InterbankClearing = 2,

    /// <summary>The bank's currency position: takes one currency in and gives the other out.</summary>
    ForeignExchange = 3,

    /// <summary>Counterpart of balances that existed before the double-entry ledger.</summary>
    OpeningBalances = 4,
}

/// <summary>
/// The bank's internal ledger accounts: one per role and currency, with fixed identifiers. They hold no running
/// balance (it would serialize every deposit in the bank on one row); their balance is the sum of their entries.
/// </summary>
public static class InternalLedgerAccounts
{
    private static readonly string[] Currencies = ["USD", "EUR", "GBP", "INR"];

    public static IReadOnlyList<InternalLedgerAccount> All { get; } =
        [.. from role in Enum.GetValues<InternalAccountRole>() from currency in Currencies select Create(role, currency)];

    public static InternalLedgerAccount Get(InternalAccountRole role, string currency) =>
        All.FirstOrDefault(a => a.Role == role && a.Currency == currency)
        ?? throw new DomainException(TransactionErrors.CurrencyMismatch, $"The ledger does not support {currency}.");

    private static InternalLedgerAccount Create(InternalAccountRole role, string currency)
    {
        var id = Guid.ParseExact(
            string.Create(CultureInfo.InvariantCulture, $"00000000-0000-0000-{(int)role:D4}-{Array.IndexOf(Currencies, currency) + 1:D12}"), "D");
        var prefix = role switch
        {
            InternalAccountRole.Cash => "CASH",
            InternalAccountRole.InterbankClearing => "CLEARING",
            InternalAccountRole.ForeignExchange => "FX",
            _ => "OPENING",
        };
        return new InternalLedgerAccount(id, role, $"{prefix}-{currency}", currency);
    }
}

public sealed record InternalLedgerAccount(Guid Id, InternalAccountRole Role, string Code, string Currency);
