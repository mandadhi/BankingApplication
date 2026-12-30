using Banking.BuildingBlocks.Application.Modules;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.TransactionManagement.Domain.Ledger;
using Banking.Modules.TransactionManagement.Domain.Transactions;
using Banking.Modules.TransactionManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Banking.Modules.TransactionManagement.Infrastructure.Seeding;

/// <summary>
/// Development only: opening balances and a few counter transactions for the synthetic accounts, so customers have
/// money to move. Runs once, after the account seeder, and not at all when balances were imported.
/// </summary>
internal sealed class DevelopmentTransactionSeeder(TransactionManagementDbContext db, IAccountModuleApi accounts, TimeProvider time) : IDevelopmentDataSeeder
{
    private const string Actor = "dev-seed";

    public int Order => 200;

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        if (await db.LedgerAccounts.AnyAsync(a => a.Kind == LedgerAccountKind.Customer, cancellationToken))
        {
            return;
        }

        var now = time.GetUtcNow();
        var index = 0;
        foreach (var account in await accounts.ListAccountsAsync(null, cancellationToken))
        {
            if (account.Status is not ("Active" or "Frozen"))
            {
                continue;
            }

            var party = new AccountParty(account.AccountId, account.CustomerId, account.BranchCode, account.MaskedAccountNumber, account.Currency);
            var ledger = LedgerAccount.OpenForCustomer(account.AccountId, account.Currency, account.BranchCode, now.AddDays(-25));
            db.LedgerAccounts.Add(ledger);
            Post(ledger, TransactionType.OpeningBalance, null, party, 4_000m + (index * 2_750m % 18_000m), "Opening balance", now.AddDays(-25));
            Post(ledger, TransactionType.Deposit, null, party, 1_250m + (index * 310m), $"Cash deposit at {account.BranchCode}", now.AddDays(-12 + (index % 5)));
            if (index % 2 == 0)
            {
                Post(ledger, TransactionType.Withdrawal, party, null, 300m + (index * 45m), "ATM withdrawal", now.AddDays(-4 + (index % 3)));
            }

            index++;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private void Post(LedgerAccount ledger, TransactionType type, AccountParty? source, AccountParty? destination, decimal amount, string text, DateTimeOffset at)
    {
        var channel = type == TransactionType.OpeningBalance ? TransactionChannel.System : TransactionChannel.Branch;
        var transaction = FinancialTransaction.Initiate(new TransactionDraft(type, channel, source, destination, amount, ledger.Currency, text, Actor), at);
        transaction.StartProcessing();
        transaction.Complete(PostingRules.For(transaction, source is null ? null : ledger, destination is null ? null : ledger, text, text), at);
        transaction.ClearDomainEvents();
        db.Transactions.Add(transaction);
    }
}
