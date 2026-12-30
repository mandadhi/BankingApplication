using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace Banking.Testing;

/// <summary>
/// Provides an isolated, uniquely named SQL Server database per test class fixture.
/// Server selection:
///   1. BANKING_TEST_SQLSERVER: an existing server (for example LocalDB) — a fresh database is created and dropped.
///   2. Otherwise a Testcontainers SQL Server container (requires Docker).
/// When neither is available the tests are skipped, unless BANKING_TEST_REQUIRE_DATABASE=true (set in CI),
/// in which case the fixture fails so a missing database can never turn into a silently green build.
/// </summary>
public sealed class SqlServerTestDatabase : IAsyncDisposable
{
    private const string Image = "mcr.microsoft.com/mssql/server:2022-latest";
    private MsSqlContainer? _container;
    private string? _masterConnectionString;

    public string? ConnectionString { get; private set; }

    public string? UnavailableReason { get; private set; }

    public bool IsAvailable => ConnectionString is not null;

    public async Task InitializeAsync()
    {
        var external = Environment.GetEnvironmentVariable("BANKING_TEST_SQLSERVER");
        try
        {
            if (!string.IsNullOrWhiteSpace(external))
            {
                _masterConnectionString = external;
            }
            else
            {
                _container = new MsSqlBuilder(Image).Build();
                await _container.StartAsync();
                _masterConnectionString = _container.GetConnectionString();
            }
        }
        catch (Exception ex) when (!RequireDatabase())
        {
            UnavailableReason = $"No SQL Server available for integration tests ({ex.GetType().Name}). Start Docker or set BANKING_TEST_SQLSERVER.";
            return;
        }

        ConnectionString = new SqlConnectionStringBuilder(_masterConnectionString)
        {
            InitialCatalog = $"BankingTests_{Guid.NewGuid():N}",
            TrustServerCertificate = true,
        }.ConnectionString;
    }

    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
            return;
        }

        if (_masterConnectionString is not null && ConnectionString is not null)
        {
            var database = new SqlConnectionStringBuilder(ConnectionString).InitialCatalog;
            SqlConnection.ClearAllPools();
            await using var connection = new SqlConnection(_masterConnectionString);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = $"IF DB_ID(N'{database}') IS NOT NULL BEGIN ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}]; END";
            await command.ExecuteNonQueryAsync();
        }
    }

    private static bool RequireDatabase() =>
        string.Equals(Environment.GetEnvironmentVariable("BANKING_TEST_REQUIRE_DATABASE"), "true", StringComparison.OrdinalIgnoreCase);
}
