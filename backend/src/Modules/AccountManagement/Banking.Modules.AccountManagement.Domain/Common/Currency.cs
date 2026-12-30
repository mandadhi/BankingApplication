using System.Text.RegularExpressions;
using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.AccountManagement.Domain.Common;

/// <summary>ISO 4217 alphabetic currency code.</summary>
public sealed partial record Currency
{
    private Currency(string code) => Code = code;

    public string Code { get; }

    public static Currency From(string? code)
    {
        var normalised = code?.Trim().ToUpperInvariant();
        if (normalised is null || !IsoCode().IsMatch(normalised))
        {
            throw new DomainException("currency.invalid", "Currency must be a three-letter ISO 4217 code.");
        }

        return new Currency(normalised);
    }

    public override string ToString() => Code;

    [GeneratedRegex("^[A-Z]{3}$", RegexOptions.CultureInvariant)]
    private static partial Regex IsoCode();
}
