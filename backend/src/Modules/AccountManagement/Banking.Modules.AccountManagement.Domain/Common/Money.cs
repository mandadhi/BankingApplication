using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.AccountManagement.Domain.Common;

/// <summary>An amount in a specific currency. Always decimal, never floating point.</summary>
public sealed record Money(decimal Amount, Currency Currency)
{
    public bool IsZero => Amount == 0m;

    public static Money Zero(Currency currency) => new(0m, currency);

    public void EnsureSameCurrency(Money other)
    {
        if (other.Currency != Currency)
        {
            throw new DomainException("money.currency_mismatch", $"Cannot combine {Currency} and {other.Currency} amounts.");
        }
    }
}
