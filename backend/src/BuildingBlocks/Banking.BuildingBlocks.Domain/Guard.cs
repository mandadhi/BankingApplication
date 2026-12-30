namespace Banking.BuildingBlocks.Domain;

/// <summary>Small set of argument guards used by value objects and aggregates.</summary>
public static class Guard
{
    public static string NotNullOrWhiteSpace(string? value, string code, string message)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException(code, message);
        }

        return value;
    }

    public static DateTimeOffset Utc(DateTimeOffset value, string parameterName)
    {
        if (value.Offset != TimeSpan.Zero)
        {
            throw new DomainException("domain.timestamp_not_utc", $"'{parameterName}' must be a UTC timestamp.");
        }

        return value;
    }
}
