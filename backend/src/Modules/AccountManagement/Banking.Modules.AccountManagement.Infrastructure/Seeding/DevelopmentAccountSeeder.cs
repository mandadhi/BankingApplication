using Banking.BuildingBlocks.Application.Modules;
using Banking.Modules.AccountManagement.Application.Abstractions;
using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.Common;
using Banking.Modules.AccountManagement.Infrastructure.Integrations;
using Banking.Modules.AccountManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Banking.Modules.AccountManagement.Infrastructure.Seeding;

/// <summary>
/// Development only: synthetic accounts for the configured synthetic customers, created through the domain model
/// so every invariant (lifecycle, history, maker-checker) holds. Runs once: skipped when any account exists.
/// </summary>
internal sealed class DevelopmentAccountSeeder(
    AccountManagementDbContext db,
    IAccountNumberGenerator numbers,
    IOptions<AccountIntegrationOptions> options,
    TimeProvider time) : IDevelopmentDataSeeder
{
    private const string Maker = "dev-seed-maker";
    private const string Checker = "dev-seed-checker";
    private static readonly string[] Branches = ["BR001", "BR002"];
    private static readonly string[] Types = ["SAVINGS", "CURRENT", "SALARY"];
    private static readonly string[] Currencies = ["USD", "EUR", "GBP"];

    public int Order => 100;

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (await db.BankAccounts.AnyAsync(cancellationToken))
        {
            return;
        }

        var types = await db.AccountTypes.ToDictionaryAsync(t => t.Id, cancellationToken);
        var now = time.GetUtcNow();
        var index = 0;
        foreach (var customerId in options.Value.SyntheticCustomerIds)
        {
            for (var n = 0; n < 3; n++, index++)
            {
                var account = BankAccount.Open(
                    AccountId.New(),
                    await numbers.NextAsync(cancellationToken),
                    CustomerId.From(customerId),
                    types[Types[index % Types.Length]],
                    Currency.From(Currencies[index % Currencies.Length]),
                    BranchReference.From(Branches[index % Branches.Length]),
                    Maker,
                    now.AddDays(-30 + index));

                // Spread the synthetic accounts across lifecycle states.
                if (index % 4 != 0)
                {
                    account.Activate(Checker, now.AddDays(-29 + index));
                }

                if (index % 5 == 2)
                {
                    account.Freeze("Synthetic data: suspicious activity review", Checker, now.AddDays(-28 + index));
                }

                db.BankAccounts.Add(account);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
