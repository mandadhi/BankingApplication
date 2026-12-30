using System.Net;
using System.Net.Http.Json;
using Banking.Modules.Operations.Application.DTOs;
using Banking.Modules.TransactionManagement.Application.DTOs;
using Banking.Platform.Audit;
using Shouldly;
using TransactionManagement.Testing;

namespace TransactionManagement.Api.Tests;

public sealed class StaffAccessAndFlowApiTests(BankFactory bank) : IClassFixture<BankFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("transactions")]
    [InlineData("transactions/summary")]
    [InlineData("transactions/flow")]
    [InlineData("transfers")]
    public async Task Employees_MustNameACustomerOrAccount_CustomersAndAuditorsNeedNot(string path)
    {
        var account = await bank.OpenAccountAsync(balance: 1m);
        foreach (var employee in new[] { bank.Teller(), bank.Manager(), bank.As("admin", "BankAdmin") })
        {
            (await employee.GetAsync($"/api/v1/{path}", Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await employee.GetAsync($"/api/v1/{path}?accountId={account}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        (await bank.Customer().GetAsync($"/api/v1/{path}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await bank.As("auditor", "Auditor").GetAsync($"/api/v1/{path}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ReviewQueue_StaysOpenToManagers()
    {
        (await bank.Manager().GetAsync("/api/v1/transfers?status=PendingReview", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await bank.Manager().GetAsync("/api/v1/transfers?status=Completed", Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CustomerFilter_ReturnsThatCustomerOnly_AndRespectsTheBranch()
    {
        var customer = Guid.NewGuid();
        await bank.OpenAccountAsync(customer, 12m);
        await bank.OpenAccountAsync(Guid.NewGuid(), 99m);
        (await bank.Teller().GetAsync<Page>($"transactions?customerId={customer}")).Items.ShouldHaveSingleItem().Amount.ShouldBe(12m);
        (await bank.Teller("teller-2").GetAsync<Page>($"transactions?customerId={customer}")).Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Flow_SplitsCreditedAndDebited_FromEachSidesPointOfView()
    {
        var (from, to) = (await bank.OpenAccountAsync(BankFactory.Bob, 100m), await bank.OpenAccountAsync(BankFactory.Bob));
        var outside = await bank.OpenAccountAsync(BankFactory.Bob, 7m, "EUR");
        await bank.Teller().PostMoneyAsync("withdraw", new { accountId = from, amount = 15m, currency = "USD" });
        await bank.Teller().PostMoneyAsync("withdraw", new { accountId = from, amount = 5000m, currency = "USD" });
        (await bank.Customer("bob").PostMoneyAsync("transfer", new { sourceAccountId = from, destinationAccountId = to, amount = 30m, currency = "USD" })).EnsureSuccessStatusCode();

        var sender = await bank.Teller().GetAsync<MoneyFlowDto>($"transactions/flow?accountId={from}");
        var usd = sender.Currencies.ShouldHaveSingleItem();
        (usd.Credited, usd.Debited, usd.Net).ShouldBe((new AmountCountDto(1, 100m), new AmountCountDto(2, 45m), 55m));
        var receiver = (await bank.Teller().GetAsync<MoneyFlowDto>($"transactions/flow?accountId={to}")).Currencies.ShouldHaveSingleItem();
        (receiver.Credited.Amount, receiver.Debited.Amount).ShouldBe((30m, 0m));

        var own = await bank.Customer("bob").GetAsync<MoneyFlowDto>("transactions/flow?period=Year");
        own.Currencies.Select(c => (c.Currency, c.Credited.Amount, c.Debited.Amount)).ShouldBe([("EUR", 7m, 0m), ("USD", 130m, 45m)]);
        own.Buckets.ShouldAllBe(b => b.Start.Day == 1);
        outside.ShouldNotBe(from);
    }

    [Fact]
    public async Task Flow_PaymentBetweenBranches_CountsOnlyTheSideInScope()
    {
        var customer = Guid.NewGuid();
        var from = await bank.OpenAccountAsync(BankFactory.Alice, 50m);
        var to = await bank.OpenAccountAsync(customer, branch: "BR002");
        (await bank.Customer().PostTransferAsync(from, to, bank)).EnsureSuccessStatusCode();

        var received = await bank.Teller("teller-2").GetAsync<MoneyFlowDto>($"transactions/flow?customerId={customer}");
        (received.Currencies.ShouldHaveSingleItem().Credited.Amount, received.Currencies[0].Debited.Amount).ShouldBe((10m, 0m));
        (await bank.Teller().GetAsync<MoneyFlowDto>($"transactions/flow?customerId={customer}")).Currencies.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Month", "2024-02-10", "2024-02-01", "2024-02-29")]
    [InlineData("Quarter", "2024-12-31", "2024-10-01", "2024-12-31")]
    [InlineData("Quarter", "2024-05-01", "2024-04-01", "2024-06-30")]
    [InlineData("Year", "2024-07-04", "2024-01-01", "2024-12-31")]
    public async Task Flow_CoversTheWholeCalendarPeriod(string period, string on, string from, string to)
    {
        var flow = await bank.Customer().GetAsync<MoneyFlowDto>($"transactions/flow?period={period}&on={on}");
        (flow.Period, flow.From, flow.To).ShouldBe((period, DateOnly.Parse(from), DateOnly.Parse(to)));
        flow.Currencies.ShouldBeEmpty();
    }

    [Fact]
    public async Task AuditTrail_IsForAuditorsOnly_AndShowsWhoDidWhat()
    {
        foreach (var other in new[] { bank.Customer(), bank.Teller(), bank.Manager(), bank.As("admin", "BankAdmin") })
        {
            (await other.GetAsync("/api/v1/audit/entries", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await other.GetAsync("/api/v1/audit/summary", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        var account = await bank.OpenAccountAsync();
        (await bank.Customer().PostAsJsonAsync($"/api/v1/accounts/{account}/closure", new { reason = "x" }, Ct)).EnsureSuccessStatusCode();
        (await bank.Teller().PostAsJsonAsync($"/api/v1/accounts/{account}/closure", new { reason = "x" }, Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var auditor = bank.As("auditor", "Auditor");
        var entries = await auditor.GetAsync<AuditPage>("audit/entries?pageSize=100&actor=alice");
        entries.Items.ShouldAllBe(e => e.Actor == "alice");
        entries.Items.ShouldContain(e => e.Action == "RequestAccountClosureCommand" && e.ResourceId == account.ToString() && e.Outcome == "Succeeded");
        (await auditor.GetAsync<AuditPage>("audit/entries?outcome=Denied")).Items.ShouldContain(e => e.Action == "RequestAccountClosureCommand" && e.Actor == "teller-1");
        (await auditor.GetAsync<AuditPage>("audit/entries?to=2020-01-01")).TotalCount.ShouldBe(0);
        (await auditor.GetAsync<AuditSummaryDto>("audit/summary")).Denied.ShouldBeGreaterThan(0);
        (await auditor.GetAsync("/api/v1/audit/entries?pageSize=5000", Ct)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Employees_CarryTheirManagersName_EvenFromOutsideTheBranch()
    {
        await bank.ExecuteAsync(
            """
            INSERT INTO [operations].[Employees] ([SubjectId], [FullName], [Email], [Role], [JobTitle], [BranchCode], [ManagerSubjectId], [IsActive])
            VALUES ('boss', 'Ada Boss', 'a@x.test', 'BankAdmin', 'Head of Bank', NULL, NULL, 1),
                   ('lead', 'Lee Lead', 'l@x.test', 'BranchManager', 'Branch Manager', 'BR001', 'boss', 1)
            """);
        var lead = (await bank.Manager().GetAsync<List<EmployeeDto>>("employees")).ShouldHaveSingleItem();
        (lead.ManagerName, lead.ManagerJobTitle).ShouldBe(("Ada Boss", "Head of Bank"));
    }

    private sealed record Page(IReadOnlyList<TransactionDto> Items, int TotalCount);

    private sealed record AuditPage(IReadOnlyList<AuditEntryDto> Items, int TotalCount);
}

internal static class TransferClient
{
    /// <summary>Sends 10 USD: to another bank, or to an account of this bank.</summary>
    public static async Task<HttpResponseMessage> PostTransferAsync(this HttpClient client, Guid source, Guid? destination = null, BankFactory? bank = null)
    {
        var number = destination is { } id ? await bank!.ScalarAsync<string>($"SELECT [AccountNumber] FROM [account].[BankAccounts] WHERE [Id] = '{id}'") : null;
        object body = number is null
            ? new { sourceAccountId = source, type = "Interbank", amount = 10m, beneficiaryName = "Carl", beneficiaryAccountNumber = "12345678", bankCode = "NORTHBNK" }
            : new { sourceAccountId = source, type = "Internal", amount = 10m, destinationAccountNumber = number };
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/transfers") { Content = JsonContent.Create(body) };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
