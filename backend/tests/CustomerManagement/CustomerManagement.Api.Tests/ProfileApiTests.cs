using System.Net;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.CustomerManagement.Application.DTOs;
using Banking.Modules.CustomerManagement.Domain.Customers;
using CustomerManagement.Testing;
using Shouldly;
using TransactionManagement.Testing;

namespace CustomerManagement.Api.Tests;

public sealed class ProfileApiTests(CustomerBankFactory bank) : IClassFixture<CustomerBankFactory>
{
    [Fact]
    public async Task ATeller_RegistersAProspect_AtTheirOwnBranchOnly()
    {
        var body = CustomerBankFactory.Details();
        body["branchCode"] = "br001";
        var response = await bank.Teller().PostAsync("customers", body);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var customer = await response.ReadAsync<CustomerProfileDto>();
        (customer.Status, customer.KycStatus, customer.HomeBranchCode).ShouldBe(("Prospect", "Pending", "BR001"));
        customer.CustomerNumber.ShouldMatch("^C[0-9]{8}$");
        customer.NationalIdMasked.ShouldBe("••••" + ((string)body["nationalId"]!)[^4..]);
        response.Headers.Location!.ToString().ShouldEndWith($"/customers/{customer.CustomerId}");

        await (await bank.Teller().PostAsync("customers", body)).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, CustomerErrors.NationalIdInUse);
        (await bank.Teller("teller-2").PostAsync("customers", body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        foreach (var other in new[] { bank.Customer(), bank.As("auditor", "Auditor") })
        {
            (await other.PostAsync("customers", body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        body["email"] = "not-an-address";
        body["dateOfBirth"] = "2020-01-01";
        (await bank.Teller().PostAsync("customers", body)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ACustomer_SeesNobodyElse()
    {
        var (mine, id) = await bank.SignUpAsync();
        var (other, _) = await bank.SignUpAsync();
        foreach (var path in new[] { "", "/accounts", "/transactions", "/relationships", "/kyc", "/documents" })
        {
            (await mine.StatusOfAsync($"customers/{id}{path}")).ShouldBe(HttpStatusCode.OK, path);
            (await other.StatusOfAsync($"customers/{id}{path}")).ShouldBe(HttpStatusCode.NotFound, path);
        }

        (await mine.StatusOfAsync("customers")).ShouldBe(HttpStatusCode.Forbidden);
        (await mine.StatusOfAsync($"customers/{id}/audit-history")).ShouldBe(HttpStatusCode.Forbidden);
        (await mine.PutAsync($"customers/{id}", CustomerBankFactory.Details())).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await mine.PostAsync($"customers/{id}/status", new { status = "Closed", reason = "x" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await other.PutAsync($"customers/{id}/mailing-address", Address("PO Box 9"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        using var anonymous = bank.CreateClient();
        (await anonymous.StatusOfAsync($"customers/{id}")).ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Changes_NeedTheCustomersBranch_AndForActiveCustomersAManager()
    {
        var (_, id) = await bank.OnboardAsync("Mina", "Branch");
        var details = CustomerBankFactory.Details("Mina", "Branch");
        details["nationalId"] = null;
        details["phone"] = "+1 555 0142";
        (await bank.Teller().PutAsync($"customers/{id}", details)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await bank.Manager("manager-2").PutAsync($"customers/{id}", details)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await bank.As("auditor", "Auditor").PutAsync($"customers/{id}", details)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var updated = await (await bank.Manager().PutAsync($"customers/{id}", details)).ReadAsync<CustomerProfileDto>();
        (updated.Phone, updated.KycStatus).ShouldBe(("+1 555 0142", "Verified"));

        details["lastName"] = "Renamed";
        updated = await (await bank.Manager().PutAsync($"customers/{id}", details)).ReadAsync<CustomerProfileDto>();
        (updated.LastName, updated.KycStatus, updated.Status).ShouldBe(("Renamed", "Pending", "Active"));
    }

    [Fact]
    public async Task AVerifiedCustomer_ChangesContactDetails_ButNotTheirName()
    {
        var (client, _) = await bank.OnboardAsync("Lena", "Locked");
        var details = CustomerBankFactory.Details("Lena", "Locked");
        details["nationalId"] = null;
        details["city"] = "Shelbyville";
        (await (await client.PutAsync("customers/me", details)).ReadAsync<CustomerProfileDto>()).City.ShouldBe("Shelbyville");
        details["lastName"] = "Other";
        await (await client.PutAsync("customers/me", details)).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, CustomerErrors.VerifiedIdentityLocked);
    }

    [Fact]
    public async Task MailingAddress_CanBeSet_Replaced_AndRemoved()
    {
        var (client, id) = await bank.SignUpAsync();
        (await (await client.PutAsync($"customers/{id}/mailing-address", Address("PO Box 1"))).ReadAsync<CustomerProfileDto>()).MailingAddress!.AddressLine.ShouldBe("PO Box 1");
        (await (await client.PutAsync($"customers/{id}/mailing-address", Address("PO Box 2"))).ReadAsync<CustomerProfileDto>()).MailingAddress!.AddressLine.ShouldBe("PO Box 2");
        (await client.PutAsync($"customers/{id}/mailing-address", Address(""))).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await (await client.DeleteAsync($"/api/v1/customers/{id}/mailing-address", TestContext.Current.CancellationToken)).ReadAsync<CustomerProfileDto>()).MailingAddress.ShouldBeNull();
        (await bank.ScalarAsync<int>($"SELECT COUNT(*) FROM [customer].[CustomerAddresses] WHERE [CustomerId] = '{id}' AND [ValidToUtc] IS NOT NULL")).ShouldBe(2);
    }

    [Fact]
    public async Task Closing_NeedsEverythingElseClosedFirst_AndIsFinal()
    {
        var (client, id) = await bank.OnboardAsync();
        var account = await bank.OpenAccountAsync(id);
        var manager = bank.Manager();
        await (await manager.PostAsync($"customers/{id}/status", new { status = "Closed", reason = "Moved away" })).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, CustomerErrors.HasOpenAccounts);
        (await (await manager.PostAsync($"customers/{id}/status", new { status = "Suspended", reason = "Under investigation" })).ReadAsync<CustomerProfileDto>()).Status.ShouldBe("Suspended");
        await bank.ExecuteAsync($"UPDATE [account].[BankAccounts] SET [Status] = 4, [ClosedAtUtc] = SYSUTCDATETIME() WHERE [Id] = '{account}'");
        (await (await manager.PostAsync($"customers/{id}/status", new { status = "Closed", reason = "Moved away" })).ReadAsync<CustomerProfileDto>()).Status.ShouldBe("Closed");

        await (await manager.PostAsync($"customers/{id}/status", new { status = "Active", reason = "x" })).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, CustomerErrors.InvalidStatusTransition);
        await (await client.UploadAsync(id)).ShouldFailAsync(HttpStatusCode.UnprocessableEntity, CustomerErrors.Closed);
        (await bank.Teller().PostAsync($"customers/{id}/status", new { status = "Closed", reason = "x" })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Directory_Searches_Filters_AndSorts()
    {
        var (_, zoe) = await bank.OnboardAsync("Zoe", "Searchable");
        var (_, adam) = await bank.SignUpAsync("Adam", "Searchable");
        var staff = bank.Teller("teller-2"); // the directory is bank-wide
        var profile = await staff.GetAsync<CustomerProfileDto>($"customers/{zoe}");

        (await Find("search=searchable")).ShouldBe([adam, zoe]);
        (await Find("search=searchable&descending=true")).ShouldBe([zoe, adam]);
        (await Find("search=searchable&sort=Number")).ShouldBe([zoe, adam]);
        (await Find("search=searchable&sort=Registered&descending=true")).ShouldBe([adam, zoe]);
        (await Find("search=zoe searchable")).ShouldBe([zoe]);
        (await Find("search=zoe.searchable@")).ShouldBe([zoe]);
        (await Find($"search={profile.CustomerNumber}")).ShouldBe([zoe]);
        (await Find($"search={zoe}")).ShouldBe([zoe]);
        (await Find("search=searchable&status=Prospect")).ShouldBe([adam]);
        (await Find("search=searchable&kycStatus=Verified")).ShouldBe([zoe]);
        (await Find("search=searchable&kycExpiresBy=2099-01-31")).ShouldBe([zoe]);
        (await Find("search=searchable&kycExpiresBy=2099-01-30")).ShouldBeEmpty();
        var today = DateTimeOffset.UtcNow.ToString("yyyy-MM-dd");
        (await Find($"search=searchable&registeredFrom={today}&registeredTo={DateTimeOffset.UtcNow.AddDays(1):yyyy-MM-dd}")).Count.ShouldBe(2);
        (await Find("search=searchable&registeredTo=2020-01-01")).ShouldBeEmpty();
        (await Find("search=%25")).ShouldBeEmpty();

        var second = await staff.GetAsync<PagedResult<CustomerSummaryDto>>("customers?search=searchable&page=2&pageSize=1");
        (second.TotalCount, second.Items.ShouldHaveSingleItem().CustomerId).ShouldBe((2, zoe));

        await bank.ExecuteAsync($"UPDATE [customer].[Customers] SET [KycExpiresOn] = '2020-01-01' WHERE [Id] = '{zoe}'");
        (await Find("search=searchable&kycStatus=Expired")).ShouldBe([zoe]);
        (await Find("search=searchable&kycStatus=Verified")).ShouldBeEmpty();
        (await staff.GetAsync<CustomerProfileDto>($"customers/{zoe}")).KycStatus.ShouldBe("Expired");

        (await staff.StatusOfAsync("customers?registeredFrom=2026-02-01&registeredTo=2026-01-01")).ShouldBe(HttpStatusCode.BadRequest);
        (await staff.StatusOfAsync("customers?status=Nonsense")).ShouldBe(HttpStatusCode.BadRequest);
        (await bank.As("no-branch", "Teller").GetAsync<PagedResult<CustomerSummaryDto>>("customers")).TotalCount.ShouldBe(0);

        async Task<List<Guid>> Find(string query) => [.. (await staff.GetAsync<PagedResult<CustomerSummaryDto>>($"customers?{query}")).Items.Select(c => c.CustomerId)];
    }

    [Fact]
    public async Task AccountsAndTransactions_ComeFromTheirModules_LimitedToTheBranch()
    {
        var (client, id) = await bank.OnboardAsync();
        var first = await bank.OpenAccountAsync(id, 100m);
        var second = await bank.OpenAccountAsync(id, 25m, branch: "BR002");
        (await client.GetAsync<List<CustomerAccountDto>>($"customers/{id}/accounts")).Select(a => a.AccountId).ShouldBe([first, second], ignoreOrder: true);
        (await client.GetAsync<List<CustomerTransactionDto>>($"customers/{id}/transactions")).Select(t => t.Amount).ShouldBe([25m, 100m]);
        (await client.GetAsync<List<CustomerTransactionDto>>($"customers/{id}/transactions?take=1")).ShouldHaveSingleItem().AccountId.ShouldBe(second);
        (await client.StatusOfAsync($"customers/{id}/transactions?take=0")).ShouldBe(HttpStatusCode.BadRequest);

        (await bank.Teller().GetAsync<List<CustomerAccountDto>>($"customers/{id}/accounts")).ShouldHaveSingleItem().AccountId.ShouldBe(first);
        (await bank.Teller().GetAsync<List<CustomerTransactionDto>>($"customers/{id}/transactions")).ShouldHaveSingleItem().Amount.ShouldBe(100m);
        (await bank.As("auditor", "Auditor").GetAsync<List<CustomerAccountDto>>($"customers/{id}/accounts")).Count.ShouldBe(2);
    }

    private static object Address(string line) => new { addressLine = line, city = "Springfield", postalCode = "12345", country = "USA" };
}
