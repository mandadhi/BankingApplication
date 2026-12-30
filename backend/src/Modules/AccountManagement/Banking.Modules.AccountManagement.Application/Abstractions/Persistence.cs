using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.AccountTypes;

namespace Banking.Modules.AccountManagement.Application.Abstractions;

/// <summary>Write-side access to the BankAccount aggregate. Implemented with EF Core in the module's infrastructure.</summary>
public interface IBankAccountRepository
{
    Task<BankAccount?> GetByIdAsync(AccountId id, CancellationToken cancellationToken);

    void Add(BankAccount account);

    Task<int> CountPendingForCustomerAsync(Banking.Modules.AccountManagement.Domain.Common.CustomerId customerId, CancellationToken cancellationToken);
}

public interface IAccountTypeRepository
{
    Task<AccountType?> GetByCodeAsync(string code, CancellationToken cancellationToken);
}

/// <summary>
/// Commits the module's changes, together with its outbox messages, in one database transaction.
/// Translates optimistic concurrency failures to <see cref="Banking.BuildingBlocks.Application.Exceptions.ConflictException"/>.
/// </summary>
public interface IAccountManagementUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>Allocates unique account numbers (database sequence in production).</summary>
public interface IAccountNumberGenerator
{
    Task<AccountIdentifier> NextAsync(CancellationToken cancellationToken);
}
