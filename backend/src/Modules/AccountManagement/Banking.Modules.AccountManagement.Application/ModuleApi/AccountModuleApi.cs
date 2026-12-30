using Banking.Modules.AccountManagement.Application.Abstractions;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.AccountManagement.Domain.Accounts;

namespace Banking.Modules.AccountManagement.Application.ModuleApi;

/// <summary>Implementation of the public synchronous contract, backed by the module's own read side.</summary>
internal sealed class AccountModuleApi(IAccountQueries queries) : IAccountModuleApi
{
    public async Task<AccountStatusSnapshot?> GetAccountStatusAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var account = await queries.GetByIdAsync(accountId, cancellationToken);
        return account is null
            ? null
            : new AccountStatusSnapshot(account.AccountId, account.CustomerId, account.Status, account.Currency, account.BranchCode, account.Status == "Active")
            {
                MaskedAccountNumber = new string('*', account.AccountNumber.Length - 4) + account.AccountNumber[^4..],
                AccountTypeCode = account.AccountTypeCode,
            };
    }

    public Task<AccountStatusSnapshot?> FindByAccountNumberAsync(string accountNumber, CancellationToken cancellationToken) =>
        queries.FindSnapshotByNumberAsync(accountNumber, cancellationToken);

    public Task<IReadOnlyList<AccountStatusSnapshot>> ListAccountsAsync(string? status, CancellationToken cancellationToken)
    {
        AccountStatus? parsed = status is null ? null : Enum.Parse<AccountStatus>(status, ignoreCase: true);
        return queries.ListSnapshotsAsync(parsed, cancellationToken);
    }

    public Task<IReadOnlyList<AccountStatusSnapshot>> ListCustomerAccountsAsync(Guid customerId, CancellationToken cancellationToken) =>
        queries.ListCustomerSnapshotsAsync(customerId, cancellationToken);

    public Task<AccountStatistics> GetStatisticsAsync(DateTimeOffset sinceUtc, CancellationToken cancellationToken) =>
        queries.GetStatisticsAsync(sinceUtc, cancellationToken);
}
