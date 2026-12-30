using System.Net;
using System.Net.Http.Json;
using Banking.Modules.AccountManagement.Application.DTOs;
using Shouldly;
using TransactionManagement.Testing;

namespace TransactionManagement.Api.Tests;

/// <summary>Closing an account needs the ledger and transfers too, so it is tested on the whole bank.</summary>
public sealed class AccountClosureApiTests(BankFactory bank) : IClassFixture<BankFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Task<HttpResponseMessage> Ask(HttpClient client, Guid account, string step = "", object? body = null) =>
        client.PostAsJsonAsync($"/api/v1/accounts/{account}/closure{step}", body ?? new { reason = "Not used any more" }, Ct);

    private static async Task<HttpStatusCode> Do(HttpClient client, Guid account, string step) =>
        (await client.PostAsync($"/api/v1/accounts/{account}/closure/{step}", null, Ct)).StatusCode;

    [Fact]
    public async Task CustomerAsks_ManagerApproves_AccountIsClosed()
    {
        var account = await bank.OpenAccountAsync();
        (await Ask(bank.Customer(), account)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await (await Ask(bank.Customer(), account)).TextAsync()).ShouldContain("account.closure_already_requested");

        (await bank.Manager().GetAsync<List<ClosureQueueItemDto>>("accounts/closures")).ShouldContain(c => c.AccountId == account && c.Reason == "Not used any more");
        (await bank.Manager("manager-2").GetAsync<List<ClosureQueueItemDto>>("accounts/closures")).ShouldNotContain(c => c.AccountId == account);
        (await Do(bank.Manager("manager-2"), account, "approve")).ShouldBe(HttpStatusCode.NotFound);
        (await Do(bank.Teller(), account, "approve")).ShouldBe(HttpStatusCode.Forbidden);
        (await Do(bank.Customer(), account, "approve")).ShouldBe(HttpStatusCode.Forbidden);

        (await Do(bank.Manager(), account, "approve")).ShouldBe(HttpStatusCode.NoContent);
        var closed = await bank.Customer().GetAsync<AccountDetailsDto>($"accounts/{account}");
        (closed.Status, closed.ClosureRequest!.Status).ShouldBe(("Closed", "Approved"));
        (await bank.Manager().GetAsync<List<ClosureQueueItemDto>>("accounts/closures")).ShouldNotContain(c => c.AccountId == account);
        (await bank.Teller().PostMoneyAsync("deposit", new { accountId = account, amount = 1m, currency = "USD" })).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task OnlyTheOwnerCanAsk_AndNeedsAReason()
    {
        var account = await bank.OpenAccountAsync();
        (await Ask(bank.Customer("bob"), account)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Ask(bank.Manager(), account)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Ask(bank.Customer(), account, body: new { reason = " " })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task MoneyInTheAccount_BlocksTheRequest_AndTheApproval()
    {
        var funded = await bank.OpenAccountAsync(balance: 5m);
        (await (await Ask(bank.Customer(), funded)).TextAsync()).ShouldContain("account.non_zero_balance");

        var empty = await bank.OpenAccountAsync();
        (await Ask(bank.Customer(), empty)).EnsureSuccessStatusCode();
        await bank.Teller().PostMoneyAsync("deposit", new { accountId = empty, amount = 3m, currency = "USD" });
        (await Do(bank.Manager(), empty, "approve")).ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await bank.Customer().GetAsync<AccountDetailsDto>($"accounts/{empty}")).ClosureRequest!.Status.ShouldBe("Pending");
    }

    [Fact]
    public async Task DeclinedWithAReason_ThenAskedAgain_ThenWithdrawn()
    {
        var account = await bank.OpenAccountAsync();
        var customer = bank.Customer();
        (await Ask(customer, account)).EnsureSuccessStatusCode();
        (await Ask(bank.Manager(), account, "/decline", new { reason = "" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Ask(bank.Manager(), account, "/decline", new { reason = "Return the card first" })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var declined = await customer.GetAsync<AccountDetailsDto>($"accounts/{account}");
        (declined.Status, declined.ClosureRequest!.Status, declined.ClosureRequest.DecisionReason).ShouldBe(("Active", "Declined", "Return the card first"));

        (await Ask(customer, account)).EnsureSuccessStatusCode();
        (await Do(bank.Customer("bob"), account, "withdraw")).ShouldBe(HttpStatusCode.NotFound);
        (await Do(customer, account, "withdraw")).ShouldBe(HttpStatusCode.NoContent);
        (await customer.GetAsync<AccountDetailsDto>($"accounts/{account}")).ClosureRequest!.Status.ShouldBe("Withdrawn");
        (await Do(customer, account, "withdraw")).ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Theory]
    [InlineData(1, HttpStatusCode.UnprocessableEntity)]
    [InlineData(3, HttpStatusCode.NoContent)]
    public async Task ATransferInProgress_BlocksTheRequest(int transferStatus, HttpStatusCode expected)
    {
        var account = await bank.OpenAccountAsync(balance: 20m);
        await bank.ExecuteAsync("IF NOT EXISTS (SELECT 1 FROM [transfer].[PartnerBanks] WHERE [Code] = 'NORTHBNK') INSERT INTO [transfer].[PartnerBanks] ([Code], [Name], [IsEnabled]) VALUES ('NORTHBNK', 'North Bank', 1)");
        var sent = await bank.Customer().PostTransferAsync(account);
        sent.StatusCode.ShouldBe(HttpStatusCode.Created, await sent.TextAsync());
        await bank.Teller().PostMoneyAsync("withdraw", new { accountId = account, amount = 10m, currency = "USD" });
        await bank.ExecuteAsync($"UPDATE [transfer].[Transfers] SET [Status] = {transferStatus} WHERE [SourceAccountId] = '{account}'");

        var response = await Ask(bank.Customer(), account);
        response.StatusCode.ShouldBe(expected, await response.TextAsync());
    }
}
