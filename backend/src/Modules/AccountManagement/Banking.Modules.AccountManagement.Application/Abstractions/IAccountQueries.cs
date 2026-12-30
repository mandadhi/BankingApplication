using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.AccountManagement.Application.DTOs;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.AccountManagement.Domain.Accounts;

namespace Banking.Modules.AccountManagement.Application.Abstractions;

/// <summary>
/// Read side. Projects straight to DTOs without tracking; query handlers never load aggregates.
/// </summary>
public interface IAccountQueries
{
    Task<AccountDetailsDto?> GetByIdAsync(Guid accountId, CancellationToken cancellationToken);

    Task<PagedResult<AccountSummaryDto>> ListAsync(AccountListCriteria criteria, CancellationToken cancellationToken);

    Task<AccountStatusSnapshot?> FindSnapshotByNumberAsync(string accountNumber, CancellationToken cancellationToken);

    Task<IReadOnlyList<AccountStatusSnapshot>> ListSnapshotsAsync(AccountStatus? status, CancellationToken cancellationToken);

    Task<IReadOnlyList<AccountStatusSnapshot>> ListCustomerSnapshotsAsync(Guid customerId, CancellationToken cancellationToken);

    Task<AccountStatistics> GetStatisticsAsync(DateTimeOffset sinceUtc, CancellationToken cancellationToken);

    /// <summary>Closure requests waiting for a decision, oldest first; all branches when <paramref name="branchCodes"/> is null.</summary>
    Task<IReadOnlyList<ClosureQueueItemDto>> ListPendingClosuresAsync(IReadOnlyCollection<string>? branchCodes, int max, CancellationToken cancellationToken);

    Task<IReadOnlyList<AccountTypeDto>> ListAccountTypesAsync(CancellationToken cancellationToken);
}

/// <summary>
/// List filter. <see cref="ScopeCustomerId"/> and <see cref="ScopeBranchCodes"/> come from the caller's access scope,
/// never from the request; the optional filters further narrow the result.
/// </summary>
public sealed record AccountListCriteria(
    bool ScopeIsGlobal,
    Guid? ScopeCustomerId,
    IReadOnlyCollection<string> ScopeBranchCodes,
    AccountStatus? Status,
    string? BranchCode,
    Guid? CustomerId,
    int Page,
    int PageSize);
