using System.Collections.Concurrent;
using Banking.BuildingBlocks.Application.Auditing;
using Banking.Testing;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AccountManagement.Api.Tests;

/// <summary>
/// Hosts the real API in the "Testing" environment. Tokens are validated by the normal JWT bearer handler against
/// a per-run test signing key; there is no authentication bypass.
/// </summary>
public class BankingApiFactory : WebApplicationFactory<Program>
{
    // Unreachable server: tests using this factory must not touch the database.
    public const string UnreachableDatabase = "Server=tcp:127.0.0.1,1;Database=Unavailable;Integrated Security=true;Connect Timeout=1;TrustServerCertificate=True";

    public RecordingAuditTrail Audit { get; } = new();

    protected virtual string ConnectionString => UnreachableDatabase;

    protected virtual IDictionary<string, string?> Settings => new Dictionary<string, string?>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:BankingPlatform", ConnectionString);
        builder.UseSetting("Database:MaxRetryCount", "0");
        builder.UseSetting("Messaging:Outbox:Enabled", "false");
        builder.UseSetting("OpenApi:Enabled", "true");
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");
        builder.UseSetting("Modules:AccountManagement:Integrations:CustomerVerification", "Synthetic");
        builder.UseSetting("Modules:AccountManagement:Integrations:BalanceProvider", "Synthetic");
        builder.UseSetting("Modules:AccountManagement:Integrations:SyntheticCustomerIds:0", TestData.KnownCustomer.ToString());
        builder.UseSetting("Modules:CustomerManagement:NationalIdHashKey", "test-only-national-id-hash-key-0123456789");
        builder.UseSetting("Authentication:LocalSignIn:SigningKey", Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)));
        foreach (var (key, value) in Settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureServices(services =>
        {
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.TokenValidationParameters.ValidIssuer = TestJwt.Issuer;
                options.TokenValidationParameters.ValidAudience = TestJwt.Audience;
                options.TokenValidationParameters.IssuerSigningKey = TestJwt.SigningKey;
            });
            services.RemoveAll<IAuditTrail>();
            services.AddSingleton<IAuditTrail>(Audit);
        });
    }
}

public static class TestData
{
    public static readonly Guid KnownCustomer = Guid.Parse("8f2b6c1e-4a7d-4c3e-9b1a-2d5e6f708192");
    public static readonly Guid OtherCustomer = Guid.Parse("1c9d3e4f-5a6b-4c7d-8e9f-0a1b2c3d4e5f");
}

public sealed class RecordingAuditTrail : IAuditTrail
{
    public ConcurrentQueue<AuditRecord> Records { get; } = new();

    public Task RecordAsync(AuditRecord record, CancellationToken cancellationToken)
    {
        Records.Enqueue(record);
        return Task.CompletedTask;
    }
}
