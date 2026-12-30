using System.Net;
using System.Net.Http.Json;
using Banking.Modules.FundTransfer.Application.Abstractions;
using Banking.Modules.FundTransfer.Application.DTOs;
using Banking.Modules.TransactionManagement.Application.DTOs;
using Banking.Modules.TransactionManagement.Contracts.Services;
using Banking.Modules.TransactionManagement.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TransactionManagement.Testing;

namespace TransactionManagement.Integration.Tests;

public sealed class LedgerDatabaseTests(BankFactory bank) : IClassFixture<BankFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SimultaneousWithdrawals_CannotOverdraw()
    {
        // The case from the requirements: 5,000 available, 4,000 and 3,000 requested at once. Repeated to give a race every chance.
        for (var round = 0; round < 10; round++)
        {
            var account = await bank.OpenAccountAsync(balance: 5000m);
            var teller = bank.Teller();
            var results = await Task.WhenAll(
                teller.PostMoneyAsync("withdraw", new { accountId = account, amount = 4000m, currency = "USD" }),
                teller.PostMoneyAsync("withdraw", new { accountId = account, amount = 3000m, currency = "USD" }));

            results.Select(r => r.StatusCode).Order().ShouldBe([HttpStatusCode.Created, HttpStatusCode.UnprocessableEntity]);
            (await bank.BalanceAsync(account)).ShouldBeOneOf(1000m, 2000m);
        }

        await bank.AssertLedgerConsistentAsync();
    }

    [Fact]
    public async Task OppositeTransfers_AtTheSameTime_NeitherDeadlockNorLoseMoney()
    {
        var (a, b) = (await bank.OpenAccountAsync(balance: 1000m), await bank.OpenAccountAsync(balance: 1000m));
        var alice = bank.Customer();
        var results = await Task.WhenAll(Enumerable.Range(0, 30).Select(i => alice.PostMoneyAsync(
            "transfer", new { sourceAccountId = i % 2 == 0 ? a : b, destinationAccountId = i % 2 == 0 ? b : a, amount = 10m, currency = "USD" })));

        results.ShouldAllBe(r => r.StatusCode == HttpStatusCode.Created);
        (await bank.BalanceAsync(a), await bank.BalanceAsync(b)).ShouldBe((1000m, 1000m));
        await bank.AssertLedgerConsistentAsync();
    }

    [Fact]
    public async Task SameKey_SentManyTimesAtOnce_PostsOnce()
    {
        var account = await bank.OpenAccountAsync();
        var teller = bank.Teller();
        var key = Guid.NewGuid().ToString();
        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ =>
            teller.PostMoneyAsync("deposit", new { accountId = account, amount = 25m, currency = "USD" }, key)));

        results.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        results.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(9);
        (await bank.BalanceAsync(account)).ShouldBe(25m);
    }

    [Fact]
    public async Task SimultaneousReversals_PostOnce()
    {
        var account = await bank.OpenAccountAsync(balance: 500m);
        var deposit = await (await bank.Teller().PostMoneyAsync("deposit", new { accountId = account, amount = 70m, currency = "USD" })).ReadAsync<TransactionDto>();
        var manager = bank.Manager();
        var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ =>
            manager.PostAsJsonAsync($"/api/v1/transactions/{deposit.TransactionId}/reverse", new { reason = "typo" }, Ct)));

        results.Count(r => r.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        results.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(4);
        (await bank.BalanceAsync(account)).ShouldBe(500m);
        await bank.AssertLedgerConsistentAsync();
    }

    [Theory]
    [InlineData("UPDATE [transactions].[LedgerEntries] SET [Amount] = 1")]
    [InlineData("DELETE FROM [transactions].[LedgerEntries]")]
    [InlineData("DELETE FROM [transactions].[TransactionAuditLogs]")]
    [InlineData("UPDATE [transactions].[LedgerAccounts] SET [Balance] = -1 WHERE [Kind] = 1")]
    [InlineData("INSERT INTO [transfer].[LedgerAccounts] ([AccountId], [Balance], [BranchCode], [Currency], [LastPostedAtUtc], [OpenedAtUtc]) VALUES (NEWID(), 0, 'BR001', 'USD', SYSUTCDATETIME(), SYSUTCDATETIME())")]
    public async Task TheDatabaseItself_RefusesToRewriteTheLedger(string sql)
    {
        await bank.OpenAccountAsync(balance: 10m);
        await Should.ThrowAsync<SqlException>(() => bank.ExecuteAsync(sql));
    }

    [Fact]
    public async Task PostingForAnotherModule_DisappearsWhenThatModuleRollsBack()
    {
        var account = await bank.OpenAccountAsync(balance: 100m);
        await using var scope = bank.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TransactionManagementDbContext>();
        var postings = scope.ServiceProvider.GetRequiredService<ILedgerPostingApi>();

        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(Ct);
            var receipt = await postings.PostAsync(
                new LedgerPostingRequest(LedgerPostingKind.CashWithdrawal, account, null, 60m, "USD", "test"), transaction.GetDbTransaction(), Ct);
            receipt.CustomerEntries.ShouldHaveSingleItem().BalanceAfter.ShouldBe(40m);
            await transaction.RollbackAsync(Ct);
        });

        (await bank.BalanceAsync(account)).ShouldBe(100m);
        await bank.AssertLedgerConsistentAsync();
    }

    [Fact]
    public async Task SendMoney_KeepsItsApi_AndPostsToTheNewLedger()
    {
        var (from, to) = (await bank.OpenAccountAsync(balance: 1000m), await bank.OpenAccountAsync(BankFactory.Bob));
        var number = await bank.ScalarAsync<string>($"SELECT RTRIM([AccountNumber]) FROM [account].[BankAccounts] WHERE [Id] = '{to}'");
        var response = await bank.Customer().PostAsJsonAsync(
            "/api/v1/transfers", new { sourceAccountId = from, type = "Internal", amount = 250m, destinationAccountNumber = number, remarks = "rent" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.TextAsync());
        var transfer = await response.ReadAsync<TransferDto>();
        transfer.Status.ShouldBe("Completed");
        (await bank.BalanceAsync(from), await bank.BalanceAsync(to)).ShouldBe((750m, 250m));

        var statement = await bank.Customer("bob").GetAsync<Page<LedgerEntryDto>>($"ledger/accounts/{to}/entries");
        var entry = statement.Items.ShouldHaveSingleItem();
        (entry.Kind, entry.Amount, entry.BalanceAfter, entry.TransferId).ShouldBe(("TransferIn", 250m, 250m, (Guid?)transfer.TransferId));
        await bank.AssertLedgerConsistentAsync();
    }

    [Fact]
    public async Task ReviewedTransfer_MovesMoneyOnlyWhenApproved_AndFailsCleanlyWithoutFunds()
    {
        var (from, to) = (await bank.OpenAccountAsync(balance: 30_000m), await bank.OpenAccountAsync(BankFactory.Bob));
        var number = await bank.ScalarAsync<string>($"SELECT RTRIM([AccountNumber]) FROM [account].[BankAccounts] WHERE [Id] = '{to}'");
        var body = new { sourceAccountId = from, type = "Internal", amount = 20_000m, destinationAccountNumber = number };
        var first = await (await bank.Customer().PostAsJsonAsync("/api/v1/transfers", body, Ct)).ReadAsync<TransferDto>();
        var second = await (await bank.Customer().PostAsJsonAsync("/api/v1/transfers", body, Ct)).ReadAsync<TransferDto>();
        first.Status.ShouldBe("PendingReview");
        (await bank.Customer().PostAsJsonAsync("/api/v1/transfers", body, Ct)).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity); // 60,000 is over the daily limit
        (await bank.BalanceAsync(from)).ShouldBe(30_000m);

        (await ApproveAsync(first)).Status.ShouldBe("Completed");
        (await ApproveAsync(second)).Status.ShouldBe("Failed");
        (await bank.BalanceAsync(from), await bank.BalanceAsync(to)).ShouldBe((10_000m, 20_000m));
        await bank.AssertLedgerConsistentAsync();
    }

    [Fact]
    public async Task InterbankTransfer_SettlesOrComesBack()
    {
        await bank.ExecuteAsync("INSERT INTO [transfer].[PartnerBanks] ([Code], [Name], [IsEnabled]) VALUES ('NORTHBNK', 'North Bank', 1)");
        var from = await bank.OpenAccountAsync(balance: 500m);
        var settled = await SendAsync("GB12345678");
        var returned = await SendAsync("GB12340000");
        (await bank.BalanceAsync(from)).ShouldBe(300m);

        // The background worker may settle them first; both paths go through the same code.
        for (var i = 0; i < 20 && await bank.BalanceAsync(from) != 400m; i++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(250), Ct); // the shortest clearing time is one second
            await using var scope = bank.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IInterbankClearingProcessor>().SettleDueAsync(Ct);
        }

        (await StatusAsync(settled)).ShouldBe("Completed");
        (await StatusAsync(returned)).ShouldBe("Returned");
        (await bank.BalanceAsync(from)).ShouldBe(400m);
        await bank.AssertLedgerConsistentAsync();

        async Task<Guid> SendAsync(string iban)
        {
            var response = await bank.Customer().PostAsJsonAsync(
                "/api/v1/transfers", new { sourceAccountId = from, type = "Interbank", amount = 100m, beneficiaryName = "Cara", beneficiaryAccountNumber = iban, bankCode = "NORTHBNK" }, Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.TextAsync());
            return (await response.ReadAsync<TransferDto>()).TransferId;
        }

        async Task<string> StatusAsync(Guid id) => (await bank.Customer().GetAsync<TransferEnvelope>($"transfers/{id}")).StatusText;
    }

    [Fact]
    public async Task CashDesk_KeepsItsApi()
    {
        var account = await bank.OpenAccountAsync();
        var teller = bank.Teller();
        var deposit = await teller.PostAsJsonAsync("/api/v1/cash/deposits", new { accountId = account, amount = 90m }, Ct);
        deposit.IsSuccessStatusCode.ShouldBeTrue(await deposit.TextAsync());
        var entry = await deposit.ReadAsync<LedgerEntryDto>();
        (entry.Kind, entry.Amount, entry.BalanceAfter).ShouldBe(("Deposit", 90m, 90m));

        var refused = await teller.PostAsJsonAsync("/api/v1/cash/withdrawals", new { accountId = account, amount = 91m }, Ct);
        refused.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await refused.TextAsync()).ShouldContain("transfer.insufficient_funds");
    }

    private async Task<TransferDto> ApproveAsync(TransferDto transfer)
    {
        var response = await bank.Manager().PostAsync($"/api/v1/transfers/{transfer.TransferId}/approve", null, Ct);
        response.IsSuccessStatusCode.ShouldBeTrue(await response.TextAsync());
        return await response.ReadAsync<TransferDto>();
    }

    private sealed record Page<T>(IReadOnlyList<T> Items, int TotalCount);

    private sealed record TransferEnvelope(string? Status, TransferDto? Transfer)
    {
        public string StatusText => Transfer?.Status ?? Status!;
    }
}
