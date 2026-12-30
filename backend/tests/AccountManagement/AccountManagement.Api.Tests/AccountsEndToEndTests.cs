using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.AccountManagement.Application.DTOs;
using Banking.Platform.Identity.Persistence;
using Banking.Platform.Persistence;
using Banking.Testing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace AccountManagement.Api.Tests;

/// <summary>Real API + real SQL Server: migrations, identity scope, MediatR pipeline, EF Core, outbox interceptor.</summary>
public sealed class DatabaseApiFactory : BankingApiFactory, IAsyncLifetime
{
    private readonly SqlServerTestDatabase _database = new();

    public string? SkipReason => _database.UnavailableReason;

    protected override string ConnectionString => _database.ConnectionString ?? UnreachableDatabase;

    public async ValueTask InitializeAsync()
    {
        await _database.InitializeAsync();
        if (!_database.IsAvailable)
        {
            return;
        }

        await Services.GetRequiredService<DatabaseMigrator>().MigrateAsync(TestContext.Current.CancellationToken);
        await using var scope = Services.CreateAsyncScope();
        var identity = scope.ServiceProvider.GetRequiredService<IdentityAccessDbContext>();
        identity.UserAccessProfiles.AddRange(
            UserAccessProfile.Create("teller-br001", null, ["BR001"], DateTimeOffset.UtcNow),
            UserAccessProfile.Create("teller-br002", null, ["BR002"], DateTimeOffset.UtcNow),
            UserAccessProfile.Create("customer-known", TestData.KnownCustomer, [], DateTimeOffset.UtcNow),
            UserAccessProfile.Create("customer-other", TestData.OtherCustomer, [], DateTimeOffset.UtcNow));
        await identity.SaveChangesAsync();
    }

    public new async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }
}

public sealed class AccountsEndToEndTests(DatabaseApiFactory factory) : IClassFixture<DatabaseApiFactory>
{
    private HttpClient Client(string subject, string role)
    {
        Assert.SkipWhen(factory.SkipReason is not null, factory.SkipReason ?? string.Empty);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwt.Create(subject, role));
        return client;
    }

    [Fact]
    public async Task TellerCreatesAccount_ThenOwnerAndBranchCanReadIt_OthersCannot()
    {
        var ct = TestContext.Current.CancellationToken;
        var teller = Client("teller-br001", "Teller");

        var create = await teller.PostAsJsonAsync(
            "/api/v1/accounts",
            new { customerId = TestData.KnownCustomer, accountTypeCode = "SAVINGS", currency = "EUR", branchCode = "BR001" },
            ct);
        create.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = (await create.Content.ReadFromJsonAsync<CreateAccountResult>(ct))!;
        created.Status.ShouldBe("PendingApproval");
        create.Headers.Location!.ToString().ShouldEndWith($"/api/v1/accounts/{created.AccountId}");

        var details = await teller.GetFromJsonAsync<AccountDetailsDto>($"/api/v1/accounts/{created.AccountId}", ct);
        details.ShouldNotBeNull();
        details.RequestedBy().ShouldBe("teller-br001");
        details!.AccountNumber.Length.ShouldBe(12);

        (await Client("customer-known", "Customer").GetAsync($"/api/v1/accounts/{created.AccountId}", ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Client("customer-other", "Customer").GetAsync($"/api/v1/accounts/{created.AccountId}", ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await Client("teller-br002", "Teller").GetAsync($"/api/v1/accounts/{created.AccountId}", ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var otherBranchList = await Client("teller-br002", "Teller").GetFromJsonAsync<PagedResult<AccountSummaryDto>>("/api/v1/accounts", ct);
        otherBranchList!.Items.ShouldNotContain(a => a.AccountId == created.AccountId);
    }

    [Fact]
    public async Task TellerCannotOpenAccountAtAnotherBranch()
    {
        var response = await Client("teller-br001", "Teller").PostAsJsonAsync(
            "/api/v1/accounts",
            new { customerId = TestData.KnownCustomer, accountTypeCode = "SAVINGS", currency = "USD", branchCode = "BR002" },
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task UnknownCustomer_Returns422WithStableCode()
    {
        var response = await Client("teller-br001", "Teller").PostAsJsonAsync(
            "/api/v1/accounts",
            new { customerId = Guid.NewGuid(), accountTypeCode = "SAVINGS", currency = "USD", branchCode = "BR001" },
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("account.customer_not_eligible");
    }

    [Fact]
    public async Task UserWithoutAccessProfile_SeesNoAccounts()
    {
        var list = await Client("unprovisioned-user", "Teller")
            .GetFromJsonAsync<PagedResult<AccountSummaryDto>>("/api/v1/accounts", TestContext.Current.CancellationToken);

        list!.TotalCount.ShouldBe(0);
    }
}

internal static class AccountDetailsExtensions
{
    public static string RequestedBy(this AccountDetailsDto dto) => dto.StatusHistory[0].ChangedBy;
}
