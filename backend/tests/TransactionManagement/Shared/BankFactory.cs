using System.Net.Http.Headers;
using System.Net.Http.Json;
using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Platform.Identity.Persistence;
using Banking.Platform.Persistence;
using Banking.Testing;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;

namespace TransactionManagement.Testing;

/// <summary>
/// The real API on a real, isolated SQL Server database: every module, the full pipeline and the production retry
/// strategy. Accounts are inserted directly because opening them is Account Management's concern, not under test here.
/// </summary>
public class BankFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static readonly Guid Alice = Guid.Parse("8f2b6c1e-4a7d-4c3e-9b1a-2d5e6f708192");
    public static readonly Guid Bob = Guid.Parse("1c9d3e4f-5a6b-4c7d-8e9f-0a1b2c3d4e5f");

    private readonly SqlServerTestDatabase _database = new();
    private int _accountNumber = 100000;

    protected virtual bool MigrateOnStart => true;

    public async ValueTask InitializeAsync()
    {
        await _database.InitializeAsync();
        if (!_database.IsAvailable || !MigrateOnStart)
        {
            return;
        }

        await MigrateAsync();
    }

    public async Task MigrateAsync()
    {
        await Services.GetRequiredService<DatabaseMigrator>().MigrateAsync(CancellationToken.None);
        await using var scope = Services.CreateAsyncScope();
        var identity = scope.ServiceProvider.GetRequiredService<IdentityAccessDbContext>();
        var now = DateTimeOffset.UtcNow;
        identity.UserAccessProfiles.AddRange(
            UserAccessProfile.Create("alice", Alice, [], now),
            UserAccessProfile.Create("bob", Bob, [], now),
            UserAccessProfile.Create("teller-1", null, ["BR001"], now),
            UserAccessProfile.Create("teller-2", null, ["BR002"], now),
            UserAccessProfile.Create("manager-1", null, ["BR001"], now),
            UserAccessProfile.Create("manager-2", null, ["BR002"], now),
            UserAccessProfile.Create("auditor", null, [], now),
            UserAccessProfile.Create("admin", null, [], now));
        await identity.SaveChangesAsync();
    }

    public new async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    /// <summary>A client signed in as a subject. Also skips the test when there is no database.</summary>
    public HttpClient As(string subject, string role)
    {
        Assert.SkipWhen(_database.UnavailableReason is not null, _database.UnavailableReason ?? string.Empty);
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwt.Create(subject, role));
        return client;
    }

    public HttpClient Customer(string subject = "alice") => As(subject, "Customer");

    public HttpClient Teller(string subject = "teller-1") => As(subject, "Teller");

    public HttpClient Manager(string subject = "manager-1") => As(subject, "BranchManager");

    /// <summary>Opens an account in the given status and, optionally, funds it through the deposit API.</summary>
    public async Task<Guid> OpenAccountAsync(Guid? customer = null, decimal balance = 0m, string currency = "USD", string branch = "BR001", int status = 2)
    {
        Assert.SkipWhen(_database.UnavailableReason is not null, _database.UnavailableReason ?? string.Empty);
        var id = Guid.NewGuid();
        var number = AccountIdentifier.FromSequence(50_000_000_000 + Interlocked.Increment(ref _accountNumber)).Value;
        await ExecuteAsync(
            $"""
            INSERT INTO [account].[BankAccounts] ([Id], [AccountNumber], [AccountTypeCode], [ActivatedAtUtc], [BranchCode], [ClosedAtUtc], [Currency], [CustomerId], [LastModifiedAtUtc], [RequestedAtUtc], [RequestedBy], [Status])
            VALUES ('{id}', '{number}', 'SAVINGS', SYSUTCDATETIME(), '{branch}', NULL, '{currency}', '{customer ?? Alice}', SYSUTCDATETIME(), SYSUTCDATETIME(), 'test', 2)
            """);
        if (balance > 0m)
        {
            var response = await Teller(branch == "BR001" ? "teller-1" : "teller-2").PostMoneyAsync("deposit", new { accountId = id, amount = balance, currency });
            response.EnsureSuccessStatusCode();
        }

        if (status != 2)
        {
            await SetStatusAsync(id, status);
        }

        return id;
    }

    public Task SetStatusAsync(Guid accountId, int status) =>
        ExecuteAsync($"UPDATE [account].[BankAccounts] SET [Status] = {status} WHERE [Id] = '{accountId}'");

    public async Task<decimal> BalanceAsync(Guid accountId) =>
        await ScalarAsync<decimal?>($"SELECT [Balance] FROM [transactions].[LedgerAccounts] WHERE [Id] = '{accountId}'") ?? 0m;

    public async Task ExecuteAsync(string sql)
    {
        await using var connection = new SqlConnection(_database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<T?> ScalarAsync<T>(string sql)
    {
        await using var connection = new SqlConnection(_database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        return await command.ExecuteScalarAsync() is { } value and not DBNull ? (T)value : default;
    }

    /// <summary>Every transaction balances per currency, and every customer balance equals the sum of its entries.</summary>
    public async Task AssertLedgerConsistentAsync()
    {
        const string Signed = "SUM(CASE WHEN [Direction] = 2 THEN [Amount] ELSE -[Amount] END)";
        var unbalanced = await ScalarAsync<int>($"SELECT COUNT(*) FROM (SELECT [TransactionId] FROM [transactions].[LedgerEntries] GROUP BY [TransactionId], [Currency] HAVING {Signed} <> 0) x");
        var wrongBalances = await ScalarAsync<int>(
            $"SELECT COUNT(*) FROM [transactions].[LedgerAccounts] a LEFT JOIN (SELECT [LedgerAccountId], {Signed} AS [Total] FROM [transactions].[LedgerEntries] GROUP BY [LedgerAccountId]) e ON e.[LedgerAccountId] = a.[Id] WHERE a.[Kind] = 1 AND a.[Balance] <> ISNULL(e.[Total], 0)");
        Assert.Equal((0, 0), (unbalanced, wrongBalances));
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:BankingPlatform", _database.ConnectionString ?? "Server=tcp:127.0.0.1,1;Database=Unavailable;Connect Timeout=1");
        builder.UseSetting("Database:MaxRetryCount", "3");
        builder.UseSetting("Messaging:Outbox:Enabled", "false");
        builder.UseSetting("RateLimiting:ReadPermitsPerMinute", "100000");
        builder.UseSetting("RateLimiting:WritePermitsPerMinute", "100000");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");
        builder.UseSetting("Modules:AccountManagement:Integrations:CustomerVerification", "Synthetic");
        builder.UseSetting("Modules:FundTransfer:ClearingNetwork", "Synthetic");
        builder.UseSetting("Modules:FundTransfer:ClearingDelay", "00:00:00");
        builder.UseSetting("Modules:CustomerManagement:NationalIdHashKey", "test-only-national-id-hash-key-0123456789");
        builder.UseSetting("Authentication:LocalSignIn:SigningKey", Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)));
        builder.ConfigureServices(services => services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.TokenValidationParameters.ValidIssuer = TestJwt.Issuer;
            options.TokenValidationParameters.ValidAudience = TestJwt.Audience;
            options.TokenValidationParameters.IssuerSigningKey = TestJwt.SigningKey;
        }));
    }
}

public static class BankClientExtensions
{
    public static async Task<HttpResponseMessage> PostMoneyAsync(this HttpClient client, string operation, object body, string? key = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/transactions/{operation}") { Content = JsonContent.Create(body) };
        request.Headers.Add("Idempotency-Key", key ?? Guid.NewGuid().ToString());
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(TestContext.Current.CancellationToken))!;

    public static async Task<T> GetAsync<T>(this HttpClient client, string path) =>
        (await client.GetFromJsonAsync<T>($"/api/v1/{path}", TestContext.Current.CancellationToken))!;

    public static Task<string> TextAsync(this HttpResponseMessage response) =>
        response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
}
