using Banking.BuildingBlocks.Application.Auditing;
using Banking.Modules.AccountManagement.Infrastructure;
using Banking.Platform.Messaging;
using Banking.Platform.Persistence;
using Banking.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace AccountManagement.Integration.Tests;

/// <summary>
/// Builds the Account Management module through its real registration (same DI as the host) against an isolated
/// database, and applies the module's migrations once per test class.
/// </summary>
public sealed class AccountDatabaseFixture : IAsyncLifetime
{
    public static readonly Guid KnownCustomer = Guid.Parse("8f2b6c1e-4a7d-4c3e-9b1a-2d5e6f708192");

    private readonly SqlServerTestDatabase _database = new();

    public ServiceProvider Services { get; private set; } = null!;

    public string? SkipReason => _database.UnavailableReason;

    public async ValueTask InitializeAsync()
    {
        await _database.InitializeAsync();
        if (!_database.IsAvailable)
        {
            return;
        }

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:BankingPlatform"] = _database.ConnectionString,
                ["Database:MaxRetryCount"] = "0",
                ["Modules:AccountManagement:Integrations:CustomerVerification"] = "Synthetic",
                ["Modules:AccountManagement:Integrations:BalanceProvider"] = "Synthetic",
                ["Modules:AccountManagement:Integrations:SyntheticCustomerIds:0"] = KnownCustomer.ToString(),
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<ICorrelationContext>(new FixedCorrelation("integration-test-correlation"));
        services.AddPlatformMessaging(configuration);
        services.AddSingleton<DatabaseMigrator>();
        new AccountManagementModule().Register(services, configuration, new TestingEnvironment());
        Services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        await Services.GetRequiredService<DatabaseMigrator>().MigrateAsync(CancellationToken.None);
    }

    public async ValueTask DisposeAsync()
    {
        if (Services is not null)
        {
            await Services.DisposeAsync();
        }

        await _database.DisposeAsync();
    }

    private sealed record FixedCorrelation(string? CorrelationId) : ICorrelationContext;

    private sealed class TestingEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";

        public string ApplicationName { get; set; } = "AccountManagement.Integration.Tests";

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
