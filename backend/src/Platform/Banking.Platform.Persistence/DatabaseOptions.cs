namespace Banking.Platform.Persistence;

/// <summary>Bound from the <c>Database</c> configuration section.</summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>Name of the connection string under <c>ConnectionStrings</c>. Supplied through user secrets or environment.</summary>
    public string ConnectionStringName { get; set; } = "BankingPlatform";

    /// <summary>Apply pending migrations at startup. Intended for local development and containers only.</summary>
    public bool ApplyMigrationsOnStartup { get; set; }

    /// <summary>Insert synthetic development data. Ignored outside the Development environment.</summary>
    public bool SeedDevelopmentData { get; set; }

    public int CommandTimeoutSeconds { get; set; } = 30;

    public int MaxRetryCount { get; set; } = 5;
}
