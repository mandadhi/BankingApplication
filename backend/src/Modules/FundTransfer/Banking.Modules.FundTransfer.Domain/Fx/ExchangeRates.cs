using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.FundTransfer.Domain.Fx;

/// <summary>
/// The bank's rate for one currency against the base currency (USD): how many units of the currency one USD buys.
/// Set by the administrator; not a live market rate.
/// </summary>
public sealed class ExchangeRate
{
    public const string BaseCurrency = "USD";
    public const decimal MaxUnitsPerBase = 1_000_000m;

    private ExchangeRate()
    {
    }

    public ExchangeRate(string currency, decimal unitsPerBase, string updatedBy, DateTimeOffset updatedAtUtc)
    {
        Currency = currency;
        Set(unitsPerBase, updatedBy, updatedAtUtc);
    }

    public string Currency { get; private set; } = string.Empty;

    public decimal UnitsPerBase { get; private set; }

    public string UpdatedBy { get; private set; } = string.Empty;

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public void Set(decimal unitsPerBase, string updatedBy, DateTimeOffset updatedAtUtc)
    {
        if (Currency == BaseCurrency && unitsPerBase != 1m)
        {
            throw new DomainException(FxErrors.InvalidRate, "The base currency's rate is always 1.");
        }

        if (unitsPerBase <= 0m || unitsPerBase > MaxUnitsPerBase || decimal.Round(unitsPerBase, 6) != unitsPerBase)
        {
            throw new DomainException(FxErrors.InvalidRate, "A rate must be greater than zero with at most six decimals.");
        }

        UnitsPerBase = unitsPerBase;
        UpdatedBy = updatedBy;
        UpdatedAtUtc = updatedAtUtc;
    }
}

/// <summary>The outcome of converting an amount: mid-market cross rate, customer rate after margin, and amount received.</summary>
public sealed record CurrencyConversion(string FromCurrency, string ToCurrency, decimal Amount, decimal MidRate, decimal Rate, decimal ConvertedAmount, decimal SpreadPercent)
{
    public bool IsCrossCurrency => FromCurrency != ToCurrency;

    /// <summary>
    /// Converts through the base currency. The bank's margin (<paramref name="spreadPercent"/>) is taken from the rate;
    /// the converted amount is rounded down to cents so the customer is never credited more than the quote.
    /// </summary>
    public static CurrencyConversion Calculate(string from, string to, decimal amount, decimal fromUnitsPerBase, decimal toUnitsPerBase, decimal spreadPercent)
    {
        amount = MoneyRules.RequirePositive(amount);
        if (from == to)
        {
            return new CurrencyConversion(from, to, amount, 1m, 1m, amount, 0m);
        }

        if (fromUnitsPerBase <= 0m || toUnitsPerBase <= 0m)
        {
            throw new DomainException(FxErrors.RateUnavailable, $"No exchange rate is set for {from} to {to}.");
        }

        if (spreadPercent is < 0m or >= 100m)
        {
            throw new DomainException(FxErrors.InvalidRate, "The exchange margin must be between 0 and 100 percent.");
        }

        var mid = decimal.Round(toUnitsPerBase / fromUnitsPerBase, 8);
        var rate = decimal.Round(mid * (1m - (spreadPercent / 100m)), 8);
        var converted = decimal.Round(amount * rate, 2, MidpointRounding.ToZero);
        if (converted <= 0m)
        {
            throw new DomainException(TransferErrors.InvalidAmount, "The amount is too small to convert.");
        }

        return new CurrencyConversion(from, to, amount, mid, rate, converted, spreadPercent);
    }
}

public static class FxErrors
{
    public const string Disabled = "fx.disabled";
    public const string RateUnavailable = "fx.rate_unavailable";
    public const string InvalidRate = "fx.invalid_rate";
}
