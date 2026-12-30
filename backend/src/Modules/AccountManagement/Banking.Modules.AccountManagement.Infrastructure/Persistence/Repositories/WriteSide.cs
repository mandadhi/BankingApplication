using Banking.BuildingBlocks.Application.Exceptions;
using Banking.Modules.AccountManagement.Application.Abstractions;
using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.AccountTypes;
using Microsoft.EntityFrameworkCore;

namespace Banking.Modules.AccountManagement.Infrastructure.Persistence.Repositories;

internal sealed class BankAccountRepository(AccountManagementDbContext db) : IBankAccountRepository
{
    public Task<BankAccount?> GetByIdAsync(AccountId id, CancellationToken cancellationToken) =>
        db.BankAccounts.Include(a => a.StatusHistory).Include(a => a.ClosureRequests).AsSplitQuery().SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

    public void Add(BankAccount account) => db.BankAccounts.Add(account);

    public Task<int> CountPendingForCustomerAsync(Domain.Common.CustomerId customerId, CancellationToken cancellationToken) =>
        db.BankAccounts.CountAsync(a => a.CustomerId == customerId && a.Status == AccountStatus.PendingApproval, cancellationToken);
}

internal sealed class AccountTypeRepository(AccountManagementDbContext db) : IAccountTypeRepository
{
    public Task<AccountType?> GetByCodeAsync(string code, CancellationToken cancellationToken) =>
        db.AccountTypes.SingleOrDefaultAsync(t => t.Id == code, cancellationToken);
}

internal sealed class AccountManagementUnitOfWork(AccountManagementDbContext db) : IAccountManagementUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            // Aggregate changes and outbox rows (added by the interceptor) commit in one transaction.
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConflictException("The account was changed by someone else. Reload it and try again.", ex);
        }
    }
}

internal sealed class SqlAccountNumberGenerator(AccountManagementDbContext db) : IAccountNumberGenerator
{
    public async Task<AccountIdentifier> NextAsync(CancellationToken cancellationToken)
    {
        // Materialise without composing: SQL Server forbids NEXT VALUE FOR inside the subquery EF adds for SingleAsync.
        var values = await db.Database
            .SqlQueryRaw<long>($"SELECT NEXT VALUE FOR [{AccountManagementDbContext.SchemaName}].[{AccountManagementDbContext.AccountNumberSequence}] AS [Value]")
            .ToListAsync(cancellationToken);
        return AccountIdentifier.FromSequence(values.Single());
    }
}
