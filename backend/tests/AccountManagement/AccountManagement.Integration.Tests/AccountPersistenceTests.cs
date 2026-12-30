using Banking.BuildingBlocks.Application.Exceptions;
using Banking.Modules.AccountManagement.Application.Abstractions;
using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.Common;
using Banking.Modules.AccountManagement.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace AccountManagement.Integration.Tests;

public sealed class AccountPersistenceTests(AccountDatabaseFixture fixture) : IClassFixture<AccountDatabaseFixture>
{
    private static readonly DateTimeOffset Now = new(2026, 1, 15, 9, 0, 0, TimeSpan.Zero);

    private AsyncServiceScope Scope()
    {
        Assert.SkipWhen(fixture.SkipReason is not null, fixture.SkipReason ?? string.Empty);
        return fixture.Services.CreateAsyncScope();
    }

    private static async Task<BankAccount> NewAccountAsync(IServiceProvider services, string branch = "BR001")
    {
        var types = services.GetRequiredService<IAccountTypeRepository>();
        var numbers = services.GetRequiredService<IAccountNumberGenerator>();
        return BankAccount.Open(
            AccountId.New(),
            await numbers.NextAsync(TestContext.Current.CancellationToken),
            CustomerId.From(AccountDatabaseFixture.KnownCustomer),
            (await types.GetByCodeAsync("SAVINGS", TestContext.Current.CancellationToken))!,
            Currency.From("USD"),
            BranchReference.From(branch),
            "maker-1",
            Now);
    }

    [Fact]
    public async Task Migrations_CreateModuleTablesAndHistoryInAccountSchemaOnly()
    {
        await using var scope = Scope();
        var db = scope.ServiceProvider.GetRequiredService<AccountManagementDbContext>();

        var schemas = await db.Database
            .SqlQueryRaw<string>("SELECT DISTINCT s.name AS [Value] FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id")
            .ToListAsync(TestContext.Current.CancellationToken);

        schemas.ShouldBe(["account"]);
        (await db.AccountTypes.CountAsync(TestContext.Current.CancellationToken)).ShouldBe(3);
    }

    [Fact]
    public async Task SaveChanges_PersistsAggregateHistoryAndOutboxMessageTogether()
    {
        Guid id;
        await using (var scope = Scope())
        {
            var account = await NewAccountAsync(scope.ServiceProvider);
            id = account.Id.Value;
            scope.ServiceProvider.GetRequiredService<IBankAccountRepository>().Add(account);
            await scope.ServiceProvider.GetRequiredService<IAccountManagementUnitOfWork>().SaveChangesAsync(TestContext.Current.CancellationToken);
            account.DomainEvents.ShouldBeEmpty();
        }

        await using (var scope = Scope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AccountManagementDbContext>();
            var loaded = await scope.ServiceProvider.GetRequiredService<IBankAccountRepository>().GetByIdAsync(new AccountId(id), TestContext.Current.CancellationToken);
            loaded.ShouldNotBeNull();
            loaded.StatusHistory.ShouldHaveSingleItem();
            loaded.AccountNumber.Value.Length.ShouldBe(12);

            var outbox = await db.OutboxMessages.AsNoTracking().Where(m => m.Content.Contains(id.ToString())).ToListAsync(TestContext.Current.CancellationToken);
            outbox.ShouldHaveSingleItem().Type.ShouldEndWith("AccountCreatedIntegrationEvent");
            outbox[0].CorrelationId.ShouldBe("integration-test-correlation");
            outbox[0].Content.ShouldNotContain(loaded.AccountNumber.Value);
        }
    }

    [Fact]
    public async Task ConcurrentUpdates_SecondWriterGetsConflict()
    {
        AccountId id;
        await using (var scope = Scope())
        {
            var account = await NewAccountAsync(scope.ServiceProvider);
            id = account.Id;
            scope.ServiceProvider.GetRequiredService<IBankAccountRepository>().Add(account);
            await scope.ServiceProvider.GetRequiredService<IAccountManagementUnitOfWork>().SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var first = Scope();
        await using var second = Scope();
        var a = await first.ServiceProvider.GetRequiredService<IBankAccountRepository>().GetByIdAsync(id, TestContext.Current.CancellationToken);
        var b = await second.ServiceProvider.GetRequiredService<IBankAccountRepository>().GetByIdAsync(id, TestContext.Current.CancellationToken);

        a!.Activate("checker-1", Now.AddMinutes(1));
        await first.ServiceProvider.GetRequiredService<IAccountManagementUnitOfWork>().SaveChangesAsync(TestContext.Current.CancellationToken);

        b!.Reject("Duplicate request", "checker-2", Now.AddMinutes(1));
        await Should.ThrowAsync<ConflictException>(() =>
            second.ServiceProvider.GetRequiredService<IAccountManagementUnitOfWork>().SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AccountNumberGenerator_ProducesUniqueValidNumbers()
    {
        await using var scope = Scope();
        var generator = scope.ServiceProvider.GetRequiredService<IAccountNumberGenerator>();

        var numbers = new List<string>();
        for (var i = 0; i < 20; i++)
        {
            numbers.Add((await generator.NextAsync(TestContext.Current.CancellationToken)).Value);
        }

        numbers.Distinct().Count().ShouldBe(20);
        numbers.ShouldAllBe(n => AccountIdentifier.Parse(n).Value == n);
    }

    [Fact]
    public async Task Queries_ApplyBranchAndCustomerScopeInSql()
    {
        await using var scope = Scope();
        var services = scope.ServiceProvider;
        var repository = services.GetRequiredService<IBankAccountRepository>();
        var inBranch = await NewAccountAsync(services, "BRQ01");
        var otherBranch = await NewAccountAsync(services, "BRQ02");
        repository.Add(inBranch);
        repository.Add(otherBranch);
        await services.GetRequiredService<IAccountManagementUnitOfWork>().SaveChangesAsync(TestContext.Current.CancellationToken);

        var queries = services.GetRequiredService<IAccountQueries>();
        var branchScoped = await queries.ListAsync(new AccountListCriteria(false, null, ["BRQ01"], null, null, null, 1, 100), TestContext.Current.CancellationToken);

        branchScoped.Items.ShouldContain(i => i.AccountId == inBranch.Id.Value);
        branchScoped.Items.ShouldNotContain(i => i.AccountId == otherBranch.Id.Value);
        branchScoped.Items.ShouldAllBe(i => i.MaskedAccountNumber.StartsWith("********", StringComparison.Ordinal));

        var otherCustomer = await queries.ListAsync(new AccountListCriteria(false, Guid.NewGuid(), [], null, null, null, 1, 100), TestContext.Current.CancellationToken);
        otherCustomer.TotalCount.ShouldBe(0);
    }

    [Fact]
    public async Task Database_RejectsInvalidStatusThroughCheckConstraint()
    {
        await using var scope = Scope();
        var db = scope.ServiceProvider.GetRequiredService<AccountManagementDbContext>();
        var account = await NewAccountAsync(scope.ServiceProvider);
        scope.ServiceProvider.GetRequiredService<IBankAccountRepository>().Add(account);
        await scope.ServiceProvider.GetRequiredService<IAccountManagementUnitOfWork>().SaveChangesAsync(TestContext.Current.CancellationToken);

        var ex = await Should.ThrowAsync<SqlException>(() =>
            db.Database.ExecuteSqlAsync($"UPDATE account.BankAccounts SET Status = 9 WHERE Id = {account.Id.Value}"));

        ex.Message.ShouldContain("CHECK constraint");
        ex.Message.ShouldContain("CK_BankAccounts_");
    }
}
