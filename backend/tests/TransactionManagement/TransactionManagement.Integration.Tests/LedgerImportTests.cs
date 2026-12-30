using System.Net;
using Banking.Modules.AccountManagement.Infrastructure.Persistence;
using Banking.Modules.FundTransfer.Infrastructure.Persistence;
using Banking.Modules.TransactionManagement.Application.DTOs;
using Banking.Platform.Persistence;
using Banking.Platform.Settings;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TransactionManagement.Testing;

namespace TransactionManagement.Integration.Tests;

/// <summary>A database as the previous release left it: Fund Transfer still owns a single-entry ledger with money in it.</summary>
public sealed class LegacyBankFactory : BankFactory
{
    protected override bool MigrateOnStart => false;

    public async Task MigrateToPreviousReleaseAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AccountManagementDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<SettingsDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<FundTransferDbContext>().GetService<IMigrator>().MigrateAsync("CrossCurrencyAndPartnerBanks");
    }
}

public sealed class LedgerImportTests
{
    private const string At = "'2026-12-20T10:00:00+00:00'";

    [Fact]
    public async Task ExistingBalancesAndHistory_AreCarriedOver()
    {
        await using var bank = new LegacyBankFactory();
        var (usd, eur) = await ArrangeAsync(bank);
        await bank.ExecuteAsync($"INSERT INTO [settings].[BankSettings] ([Key], [Value], [UpdatedBy], [UpdatedAtUtc]) VALUES ('transfers.dailyLimit', '12345.5', 'admin', {At})");

        await bank.MigrateAsync();

        (await bank.BalanceAsync(usd), await bank.BalanceAsync(eur)).ShouldBe((840m, 45m));
        await bank.AssertLedgerConsistentAsync();
        (await bank.ScalarAsync<int>("SELECT COUNT(*) FROM [transfer].[LedgerEntries] o JOIN [transactions].[LedgerEntries] n ON n.[Id] = o.[Id] AND n.[BalanceAfter] = o.[BalanceAfter] AND n.[PostedAtUtc] = o.[PostedAtUtc]")).ShouldBe(8);
        (await bank.ScalarAsync<decimal>("SELECT [Daily] FROM [transactions].[TransactionLimits] WHERE [Type] = 3 AND [Currency] = 'USD'")).ShouldBe(12345.5m);

        // Two entries of the internal transfer became one transaction; the returned payment is linked to its return.
        (await bank.ScalarAsync<int>("SELECT COUNT(*) FROM [transactions].[Transactions]")).ShouldBe(7);
        (await bank.ScalarAsync<int>("SELECT COUNT(*) FROM [transactions].[Transactions] WHERE [Status] = 5 AND [Type] = 5")).ShouldBe(1);
        (await bank.ScalarAsync<int>("SELECT COUNT(*) FROM [transactions].[TransactionReversals]")).ShouldBe(1);

        // The application can read it and keep posting on top of it.
        (await bank.Teller().PostMoneyAsync("withdraw", new { accountId = usd, amount = 840m, currency = "USD" })).StatusCode.ShouldBe(HttpStatusCode.Created);
        var history = await bank.Customer().GetAsync<TransactionPage>($"transactions/accounts/{usd}");
        history.TotalCount.ShouldBe(8);
        await bank.AssertLedgerConsistentAsync();
    }

    [Fact]
    public async Task ABalanceThatDoesNotAddUp_StopsTheUpgrade_AndLeavesNothingBehind()
    {
        await using var bank = new LegacyBankFactory();
        var (usd, _) = await ArrangeAsync(bank);
        await bank.ExecuteAsync($"UPDATE [transfer].[LedgerAccounts] SET [Balance] = 841 WHERE [AccountId] = '{usd}'");

        var error = await Should.ThrowAsync<SqlException>(() => bank.Services.GetRequiredService<DatabaseMigrator>().MigrateAsync(CancellationToken.None));

        error.Number.ShouldBe(51010);
        (await bank.ScalarAsync<int>("SELECT COUNT(*) FROM [transactions].[LedgerAccounts] WHERE [Kind] = 1")).ShouldBe(0);
        (await bank.ScalarAsync<int>("SELECT COUNT(*) FROM [transfer].[LedgerEntries]")).ShouldBe(8);
    }

    private static async Task<(Guid Usd, Guid Eur)> ArrangeAsync(LegacyBankFactory bank)
    {
        await bank.InitializeAsync();
        bank.As("alice", "Customer").Dispose(); // skips without a database
        await bank.MigrateToPreviousReleaseAsync();
        var (usd, eur) = (await bank.OpenAccountAsync(), await bank.OpenAccountAsync(BankFactory.Bob, currency: "EUR"));
        var (fx, sent, returned) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await bank.ExecuteAsync(
            $"""
            INSERT INTO [transfer].[LedgerAccounts] ([AccountId], [Currency], [BranchCode], [Balance], [OpenedAtUtc], [LastPostedAtUtc])
            VALUES ('{usd}', 'USD', 'BR001', 840, {At}, {At}), ('{eur}', 'EUR', 'BR001', 45, {At}, {At});
            INSERT INTO [transfer].[LedgerEntries] ([Id], [AccountId], [Kind], [Amount], [Currency], [BalanceAfter], [BranchCode], [Description], [TransferId], [PostedBy], [PostedAtUtc])
            VALUES
              (NEWID(), '{usd}', 1, 900, 'USD', 900, 'BR001', 'Opening balance', NULL, 'seed', {At}),
              (NEWID(), '{usd}', 2, 100, 'USD', 1000, 'BR001', 'Cash deposit', NULL, 'teller', {At}),
              (NEWID(), '{usd}', 3, -50, 'USD', 950, 'BR001', 'Cash withdrawal', NULL, 'teller', {At}),
              (NEWID(), '{usd}', 5, -50, 'USD', 900, 'BR001', 'To Bob', '{fx}', 'alice', {At}),
              (NEWID(), '{eur}', 4, 45, 'EUR', 45, 'BR001', 'From Alice', '{fx}', 'alice', {At}),
              (NEWID(), '{usd}', 6, -60, 'USD', 840, 'BR001', 'To North Bank', '{sent}', 'alice', {At}),
              (NEWID(), '{usd}', 6, -40, 'USD', 800, 'BR001', 'To North Bank', '{returned}', 'alice', {At}),
              (NEWID(), '{usd}', 7, 40, 'USD', 840, 'BR001', 'Returned by North Bank', '{returned}', 'clearing', {At});
            """);
        return (usd, eur);
    }

    private sealed record TransactionPage(IReadOnlyList<TransactionDto> Items, int TotalCount);
}
