using System.Net;
using System.Net.Http.Json;
using Banking.Modules.TransactionManagement.Application.DTOs;
using Banking.Modules.TransactionManagement.Presentation.Transactions;
using Shouldly;
using TransactionManagement.Testing;

namespace TransactionManagement.Api.Tests;

public sealed class TransactionsApiTests(BankFactory bank) : IClassFixture<BankFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Deposit_Returns201_WithLocation_AndTheBalanceShowsInAccountManagement()
    {
        var account = await bank.OpenAccountAsync();
        var response = await bank.Teller().PostMoneyAsync("deposit", new { accountId = account, amount = 120.50m, currency = "USD", description = "Counter" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.TextAsync());
        var t = await response.ReadAsync<TransactionDto>();
        response.Headers.Location!.ToString().ShouldEndWith($"/api/v1/transactions/{t.TransactionId}");
        (t.Type, t.Status, t.Amount, t.Currency, t.Channel, t.Description).ShouldBe(("Deposit", "Completed", 120.50m, "USD", "Branch", "Counter"));
        (await bank.Customer().GetStringAsync($"/api/v1/accounts/{account}/balance", Ct)).ShouldContain("120.5");
    }

    [Fact]
    public async Task RepeatedKey_Returns200_AndTheOriginalTransaction_ButConflictsForAnotherRequest()
    {
        var account = await bank.OpenAccountAsync();
        var key = Guid.NewGuid().ToString();
        var teller = bank.Teller();
        var first = await (await teller.PostMoneyAsync("deposit", new { accountId = account, amount = 10m, currency = "USD" }, key)).ReadAsync<TransactionDto>();
        var replay = await teller.PostMoneyAsync("deposit", new { accountId = account, amount = 10m, currency = "USD" }, key);
        var conflict = await teller.PostMoneyAsync("deposit", new { accountId = account, amount = 11m, currency = "USD" }, key);

        replay.StatusCode.ShouldBe(HttpStatusCode.OK);
        replay.Headers.GetValues(TransactionsController.ReplayedHeader).ShouldBe(["true"]);
        (await replay.ReadAsync<TransactionDto>()).TransactionId.ShouldBe(first.TransactionId);
        conflict.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await conflict.TextAsync()).ShouldContain("transaction.idempotency_key_reused");
        (await bank.BalanceAsync(account)).ShouldBe(10m);
    }

    [Fact]
    public async Task InvalidRequests_Return400()
    {
        var account = await bank.OpenAccountAsync();
        var teller = bank.Teller();
        (await teller.PostAsJsonAsync("/api/v1/transactions/deposit", new { accountId = account, amount = 1m, currency = "USD" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        foreach (var amount in new[] { 0m, -1m, 0.001m })
        {
            (await teller.PostMoneyAsync("deposit", new { accountId = account, amount, currency = "USD" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        (await teller.GetAsync($"/api/v1/transactions?accountId={account}&pageSize=100000", Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await teller.GetAsync($"/api/v1/transactions?accountId={account}&from=2026-02-01&to=2026-01-01", Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task WithoutAToken_Returns401()
    {
        await bank.OpenAccountAsync();
        var anonymous = bank.CreateClient();
        (await anonymous.GetAsync("/api/v1/transactions", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PostMoneyAsync("deposit", new { accountId = Guid.NewGuid(), amount = 1m, currency = "USD" })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task WrongRole_Returns403()
    {
        var account = await bank.OpenAccountAsync(balance: 10m);
        var cash = new { accountId = account, amount = 1m, currency = "USD" };
        (await bank.Customer().PostMoneyAsync("deposit", cash)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await bank.Customer().PostMoneyAsync("withdraw", cash)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await bank.As("auditor", "Auditor").PostMoneyAsync("deposit", cash)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await bank.Teller().PostAsJsonAsync($"/api/v1/transactions/{Guid.NewGuid()}/reverse", new { reason = "x" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await bank.Manager().PutAsJsonAsync("/api/v1/transactions/limits/Deposit/USD", new { perTransaction = 1m, daily = 1m }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task OtherPeoplesData_Returns404()
    {
        var account = await bank.OpenAccountAsync(balance: 10m);
        var t = (await bank.Teller().GetAsync<TransactionPage>($"transactions?accountId={account}")).Items.ShouldHaveSingleItem();

        foreach (var outsider in new[] { bank.Customer("bob"), bank.Teller("teller-2") })
        {
            (await outsider.GetAsync($"/api/v1/transactions/{t.TransactionId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await outsider.GetAsync($"/api/v1/transactions/reference/{t.Reference}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await outsider.GetAsync($"/api/v1/transactions/accounts/{account}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await outsider.GetAsync<TransactionPage>($"transactions?accountId={account}")).TotalCount.ShouldBe(0);
            (await outsider.GetAsync<TransactionSummaryDto>($"transactions/summary?accountId={account}")).TotalCount.ShouldBe(0);
        }

        (await bank.Teller("teller-2").PostMoneyAsync("withdraw", new { accountId = account, amount = 1m, currency = "USD" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await bank.Customer("bob").PostMoneyAsync("transfer", new { sourceAccountId = account, destinationAccountId = await bank.OpenAccountAsync(BankFactory.Bob), amount = 1m, currency = "USD" }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await bank.Teller().GetAsync($"/api/v1/transactions/{Guid.NewGuid()}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await bank.BalanceAsync(account)).ShouldBe(10m);
    }

    [Fact]
    public async Task RefusedTransactions_Return422_AreRecorded_AndMoveNothing()
    {
        var account = await bank.OpenAccountAsync(balance: 10m);
        var teller = bank.Teller();
        var refused = await teller.PostMoneyAsync("withdraw", new { accountId = account, amount = 11m, currency = "USD" });
        refused.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await refused.TextAsync()).ShouldContain("transaction.insufficient_funds");

        await bank.SetStatusAsync(account, 3);
        (await (await teller.PostMoneyAsync("deposit", new { accountId = account, amount = 1m, currency = "USD" })).TextAsync()).ShouldContain("transaction.account_not_active");
        (await (await teller.PostMoneyAsync("deposit", new { accountId = account, amount = 1m, currency = "EUR" })).TextAsync()).ShouldContain("transaction.currency_mismatch");

        var failed = await teller.GetAsync<TransactionPage>($"transactions?accountId={account}&status=Failed");
        failed.Items.Select(t => t.FailureCode).Order().ShouldBe(["transaction.account_not_active", "transaction.insufficient_funds"]);
        (await bank.BalanceAsync(account)).ShouldBe(10m);
    }

    [Fact]
    public async Task Details_ShowLedgerAndAudit_OnlyToThoseWhoMaySeeThem()
    {
        var (from, to) = (await bank.OpenAccountAsync(balance: 100m), await bank.OpenAccountAsync());
        var response = await bank.Customer().PostMoneyAsync("transfer", new { sourceAccountId = from, destinationAccountId = to, amount = 30m, currency = "USD" });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.TextAsync());
        var id = (await response.ReadAsync<TransactionDto>()).TransactionId;

        var own = await bank.Customer().GetAsync<TransactionDetailsDto>($"transactions/{id}");
        (own.LedgerEntries, own.AuditTrail, own.CanReverse, own.Transaction.InitiatedBy).ShouldBe((null, null, false, null));

        var manager = await bank.Manager().GetAsync<TransactionDetailsDto>($"transactions/{id}");
        manager.CanReverse.ShouldBeTrue();
        manager.Transaction.InitiatedBy.ShouldBe("alice");
        manager.LedgerEntries!.Select(e => (e.Direction, e.Amount, e.BalanceAfter)).ShouldBe([("Debit", 30m, 70m), ("Credit", 30m, 30m)]);
        manager.AuditTrail!.ShouldHaveSingleItem().Action.ShouldBe("Completed");

        var auditor = await bank.As("auditor", "Auditor").GetAsync<TransactionDetailsDto>($"transactions/{id}");
        auditor.AuditTrail.ShouldNotBeNull();
        auditor.CanReverse.ShouldBeFalse();
    }

    [Fact]
    public async Task Reversal_LinksBothTransactions_AndCannotBeRepeated()
    {
        var account = await bank.OpenAccountAsync(balance: 100m);
        var deposit = (await bank.Teller().GetAsync<TransactionPage>($"transactions?accountId={account}")).Items[0];
        var path = $"/api/v1/transactions/{deposit.TransactionId}/reverse";
        (await bank.Manager().PostAsJsonAsync(path, new { reason = " " }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await bank.Manager("manager-2").PostAsJsonAsync(path, new { reason = "x" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var response = await bank.Manager().PostAsJsonAsync(path, new { reason = "Wrong account" }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.TextAsync());
        var reversal = await response.ReadAsync<TransactionDto>();

        var original = await bank.Teller().GetAsync<TransactionDetailsDto>($"transactions/reference/{deposit.Reference}");
        original.Transaction.Status.ShouldBe("Reversed");
        (original.Reversal!.ReversalReference, original.Reversal.Reason).ShouldBe((reversal.Reference, "Wrong account"));
        (await bank.BalanceAsync(account)).ShouldBe(0m);
        (await bank.Manager().PostAsJsonAsync(path, new { reason = "again" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Reversal_OfMoneyAlreadySpent_IsRefused()
    {
        var account = await bank.OpenAccountAsync(balance: 100m);
        var deposit = (await bank.Teller().GetAsync<TransactionPage>($"transactions?accountId={account}")).Items[0];
        await bank.Teller().PostMoneyAsync("withdraw", new { accountId = account, amount = 60m, currency = "USD" });
        var response = await bank.Manager().PostAsJsonAsync($"/api/v1/transactions/{deposit.TransactionId}/reverse", new { reason = "x" }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await bank.BalanceAsync(account)).ShouldBe(40m);
    }

    [Fact]
    public async Task History_FiltersSortsAndPages()
    {
        var account = await bank.OpenAccountAsync();
        var teller = bank.Teller();
        foreach (var amount in new[] { 30m, 10m, 20m })
        {
            await teller.PostMoneyAsync("deposit", new { accountId = account, amount, currency = "USD" });
        }

        await teller.PostMoneyAsync("withdraw", new { accountId = account, amount = 5m, currency = "USD" });
        var list = $"transactions?accountId={account}";

        (await teller.GetAsync<TransactionPage>($"{list}&type=Deposit&sort=Amount&descending=false")).Items.Select(t => t.Amount).ShouldBe([10m, 20m, 30m]);
        var page = await teller.GetAsync<TransactionPage>($"{list}&page=2&pageSize=3");
        (page.TotalCount, page.Items.Count).ShouldBe((4, 1));
        var reference = (await teller.GetAsync<TransactionPage>($"{list}&type=Withdrawal")).Items.ShouldHaveSingleItem().Reference;
        (await teller.GetAsync<TransactionPage>($"{list}&reference={reference[5..].ToLowerInvariant()}")).Items.ShouldHaveSingleItem().Amount.ShouldBe(5m);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        (await teller.GetAsync<TransactionPage>($"{list}&from={today:yyyy-MM-dd}&to={today:yyyy-MM-dd}")).TotalCount.ShouldBe(4);
        (await teller.GetAsync<TransactionPage>($"{list}&to={today.AddDays(-1):yyyy-MM-dd}")).TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Summary_KeepsCurrenciesApart_AndCountsOutcomes()
    {
        var customer = Guid.NewGuid();
        var usd = await bank.OpenAccountAsync(customer, 100m, branch: "BR002");
        var eur = await bank.OpenAccountAsync(customer, 70m, "EUR", "BR002");
        var teller = bank.Teller("teller-2");
        await teller.PostMoneyAsync("withdraw", new { accountId = usd, amount = 40m, currency = "USD" });
        await teller.PostMoneyAsync("withdraw", new { accountId = usd, amount = 400m, currency = "USD" });

        var summary = await teller.GetAsync<TransactionSummaryDto>($"transactions/summary?customerId={customer}");
        (summary.TotalCount, summary.SuccessfulCount, summary.FailedCount).ShouldBe((4, 3, 1));
        summary.Currencies.Select(c => (c.Currency, c.Deposits.Amount, c.Withdrawals.Amount)).ShouldBe([("EUR", 70m, 0m), ("USD", 100m, 40m)]);
        summary.ByDate.Select(d => (d.Currency, d.Count)).ShouldBe([("EUR", 1), ("USD", 2)]);
        eur.ShouldNotBe(usd);
    }

    [Fact]
    public async Task Administrator_ChangesLimits_AndTheyApplyAtOnce()
    {
        var account = await bank.OpenAccountAsync(currency: "INR");
        var admin = bank.As("admin", "BankAdmin");
        (await admin.PutAsJsonAsync("/api/v1/transactions/limits/Deposit/INR", new { perTransaction = 50m, daily = 40m }, Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await admin.PutAsJsonAsync("/api/v1/transactions/limits/Deposit/JPY", new { perTransaction = 50m, daily = 60m }, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await admin.PutAsJsonAsync("/api/v1/transactions/limits/Deposit/INR", new { perTransaction = 50m, daily = 60m }, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await bank.Customer().GetAsync<List<TransactionLimitDto>>("transactions/limits")).Single(l => l is { Type: "Deposit", Currency: "INR" }).PerTransaction.ShouldBe(50m);
        (await (await bank.Teller().PostMoneyAsync("deposit", new { accountId = account, amount = 51m, currency = "INR" })).TextAsync()).ShouldContain("transaction.limit_exceeded");
    }

    private sealed record TransactionPage(IReadOnlyList<TransactionDto> Items, int TotalCount);
}
