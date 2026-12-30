namespace Banking.Modules.AccountManagement.Application;

/// <summary>Currencies accounts can currently be opened in. A configuration-driven list is future work.</summary>
public static class SupportedCurrencies
{
    public static readonly IReadOnlySet<string> Codes = new HashSet<string>(StringComparer.Ordinal) { "USD", "EUR", "GBP", "INR" };
}
