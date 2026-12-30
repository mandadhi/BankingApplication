using System.Net;
using Banking.Modules.CustomerManagement.Infrastructure.Persistence;
using CustomerManagement.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TransactionManagement.Testing;

namespace CustomerManagement.Integration.Tests;

/// <summary>What the database itself guarantees, whatever the application does.</summary>
public sealed class CustomerDatabaseTests(CustomerBankFactory bank) : IClassFixture<CustomerBankFactory>
{
    [Fact]
    public async Task ParallelRequests_CannotCreateDuplicates()
    {
        var (client, id) = await bank.SignUpAsync();
        await client.UploadBothAsync(id);
        var submissions = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => client.PostAsync("customer-applications", new { branchCode = "BR001" })));
        submissions.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        submissions.Where(r => r.StatusCode != HttpStatusCode.Created).ShouldAllBe(r => r.StatusCode == HttpStatusCode.Conflict);

        var body = CustomerBankFactory.Details("Twin", "Request");
        body["branchCode"] = "BR001";
        var registrations = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => bank.Teller().PostAsync("customers", body)));
        registrations.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        registrations.ShouldAllBe(r => (int)r.StatusCode < 500);
    }

    [Theory]
    [InlineData("UPDATE [customer].[Customers] SET [Status] = 5 WHERE [Id] = '{0}'", "CK_Customers_Status")]
    [InlineData("UPDATE [customer].[Customers] SET [KycStatus] = 4 WHERE [Id] = '{0}'", "CK_Customers_KycStatus")]
    [InlineData("UPDATE [customer].[Customers] SET [KycExpiresOn] = '2030-01-01' WHERE [Id] = '{0}'", "CK_Customers_KycExpiresOn")]
    [InlineData("DELETE FROM [customer].[Customers] WHERE [Id] = '{0}'", "FK_CustomerAuditLogs_Customers_CustomerId")]
    [InlineData("INSERT INTO [customer].[CustomerRelationships] ([Id],[CustomerId],[AccountId],[StartedBy],[StartedAtUtc],[EndedAtUtc]) VALUES (NEWID(),'{0}',NEWID(),'t',SYSUTCDATETIME(),SYSUTCDATETIME())", "CK_CustomerRelationships_Ended")]
    public async Task Constraints_HoldWithoutTheApplication(string sql, string constraint)
    {
        var (_, id) = await bank.SignUpAsync();
        (await Should.ThrowAsync<SqlException>(() => bank.ExecuteAsync(string.Format(null, sql, id)))).Message.ShouldContain(constraint);
    }
}

public sealed class DocumentsNotConfiguredTests
{
    private sealed class Bank : CustomerBankFactory
    {
        protected override string? DocumentKey => null;
    }

    [Fact]
    public async Task WithoutAKey_NothingIsStoredUnencrypted_AndTheRestWorks()
    {
        await using var bank = new Bank();
        await bank.InitializeAsync();
        var (client, id) = await bank.SignUpAsync();
        (await client.UploadAsync(id)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await bank.ScalarAsync<int>("SELECT COUNT(*) FROM [customer].[CustomerDocuments]")).ShouldBe(0);
        (await client.StatusOfAsync($"customers/{id}/kyc")).ShouldBe(HttpStatusCode.OK);
    }
}

public sealed class CustomerUpgradeTests
{
    private sealed class PreviousRelease : CustomerBankFactory
    {
        protected override bool MigrateOnStart => false;
    }

    [Fact]
    public async Task ExistingCustomers_AreKept_AndGetNumberStatusAndKycHistory()
    {
        await using var bank = new PreviousRelease();
        await bank.InitializeAsync();
        bank.Customer().Dispose(); // skips without a database
        var (verified, pending) = (BankFactory.Alice, BankFactory.Bob);
        await using (var scope = bank.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<CustomerManagementDbContext>().GetService<IMigrator>().MigrateAsync("InitialCreate", TestContext.Current.CancellationToken);
        }

        await InsertAsync(bank, verified, 2, "'2026-11-02T08:00:00+00:00'");
        await InsertAsync(bank, pending, 1, "NULL");
        await bank.MigrateAsync();

        (await bank.ScalarAsync<int>("SELECT COUNT(DISTINCT [CustomerNumber]) FROM [customer].[Customers] WHERE [CustomerNumber] LIKE 'C0000000[12]' AND [Email] LIKE 'legacy%'")).ShouldBe(2);
        (await bank.ScalarAsync<byte>($"SELECT [Status] FROM [customer].[Customers] WHERE [Id] = '{verified}'")).ShouldBe((byte)2);
        (await bank.ScalarAsync<byte>($"SELECT [Status] FROM [customer].[Customers] WHERE [Id] = '{pending}'")).ShouldBe((byte)1);
        (await bank.ScalarAsync<int>($"SELECT COUNT(*) FROM [customer].[CustomerKycRecords] WHERE [CustomerId] = '{verified}' AND [Basis] = 4 AND [DecidedAtUtc] = '2026-11-02T08:00:00+00:00'")).ShouldBe(1);
        (await bank.ScalarAsync<int>("SELECT COUNT(*) FROM [customer].[CustomerKycRecords]")).ShouldBe(1);

        // The application reads them, and new customers continue the numbering.
        (await (await bank.Customer().GetAsync("/api/v1/customers/me", TestContext.Current.CancellationToken)).TextAsync()).ShouldContain("\"status\":\"Active\"");
        var (_, next) = await bank.SignUpAsync();
        (await bank.ScalarAsync<string>($"SELECT [CustomerNumber] FROM [customer].[Customers] WHERE [Id] = '{next}'")).ShouldBe("C00000003");
    }

    private static Task InsertAsync(BankFactory bank, Guid id, int kycStatus, string verifiedAt) => bank.ExecuteAsync(
        $"""
        INSERT INTO [customer].[Customers] ([Id], [FirstName], [LastName], [Email], [Phone], [DateOfBirth], [AddressLine], [City], [PostalCode], [Country], [Occupation], [NationalIdHash], [NationalIdLast4], [KycStatus], [CreatedAtUtc], [UpdatedAtUtc], [VerifiedAtUtc])
        VALUES ('{id}', 'Legacy', 'Customer', 'legacy{kycStatus}@example.com', '+1 555 0100', '1980-01-01', '1 Old St', 'Town', '1', 'USA', 'Baker', '{kycStatus}{new string('A', 63)}', '1234', {kycStatus}, '2026-11-01T08:00:00+00:00', '2026-11-01T08:00:00+00:00', {verifiedAt})
        """);
}
