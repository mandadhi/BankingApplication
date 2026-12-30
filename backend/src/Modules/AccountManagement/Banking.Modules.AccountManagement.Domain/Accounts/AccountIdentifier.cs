using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.AccountManagement.Domain.Accounts;

/// <summary>
/// Customer-facing account number: 12 digits, the last being a Luhn check digit. <see cref="ToString"/> returns the
/// masked form so the full number cannot leak into logs through string interpolation.
/// </summary>
public sealed record AccountIdentifier
{
    public const int Length = 12;

    private AccountIdentifier(string value) => Value = value;

    public string Value { get; }

    public string Masked => new string('*', Length - 4) + Value[^4..];

    /// <summary>Builds an account number from an 11-digit sequence value by appending its check digit.</summary>
    public static AccountIdentifier FromSequence(long sequenceValue)
    {
        if (sequenceValue is < 10_000_000_000 or > 99_999_999_999)
        {
            throw new DomainException("account.number_sequence_out_of_range", "Account number sequence must be an 11-digit value.");
        }

        var body = sequenceValue.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return new AccountIdentifier(body + ComputeCheckDigit(body));
    }

    public static AccountIdentifier Parse(string? value)
    {
        if (value is null || value.Length != Length || !value.All(char.IsAsciiDigit) || ComputeCheckDigit(value[..^1]) != value[^1])
        {
            throw new DomainException("account.invalid_number", "Account number is not valid.");
        }

        return new AccountIdentifier(value);
    }

    public override string ToString() => Masked;

    internal static char ComputeCheckDigit(string body)
    {
        var sum = 0;
        var doubleIt = true;
        for (var i = body.Length - 1; i >= 0; i--)
        {
            var digit = body[i] - '0';
            if (doubleIt)
            {
                digit *= 2;
                if (digit > 9)
                {
                    digit -= 9;
                }
            }

            sum += digit;
            doubleIt = !doubleIt;
        }

        return (char)('0' + ((10 - (sum % 10)) % 10));
    }
}
