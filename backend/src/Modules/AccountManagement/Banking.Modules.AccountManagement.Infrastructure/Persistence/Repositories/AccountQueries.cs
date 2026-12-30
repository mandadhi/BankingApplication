using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.AccountManagement.Application.Abstractions;
using Banking.Modules.AccountManagement.Application.DTOs;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.Common;
using Microsoft.EntityFrameworkCore;

namespace Banking.Modules.AccountManagement.Infrastructure.Persistence.Repositories;

/// <summary>No-tracking read side. Value objects are projected whole and flattened in memory.</summary>
internal sealed class AccountQueries(AccountManagementDbContext db) : IAccountQueries
{
    public async Task<AccountDetailsDto?> GetByIdAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var id = new AccountId(accountId);
        var account = await db.BankAccounts
            .AsNoTracking()
            .Include(a => a.StatusHistory)
            .Include(a => a.ClosureRequests)
            .AsSplitQuery()
            .SingleOrDefaultAsync(a => a.Id == id, cancellationToken);

        return account is null
            ? null
            : new AccountDetailsDto(
                account.Id.Value,
                account.AccountNumber.Value,
                account.CustomerId.Value,
                account.AccountTypeCode,
                account.Currency.Code,
                account.Branch.Code,
                account.Status.ToString(),
                account.RequestedAtUtc,
                account.ActivatedAtUtc,
                account.ClosedAtUtc,
                account.StatusHistory
                    .OrderBy(h => h.ChangedAtUtc)
                    .Select(h => new AccountStatusHistoryDto(h.FromStatus?.ToString(), h.ToStatus.ToString(), h.Reason, h.ChangedBy, h.ChangedAtUtc))
                    .ToList())
            {
                RequestedBy = account.RequestedBy,
                ClosureRequest = account.ClosureRequests
                    .OrderByDescending(r => r.RequestedAtUtc)
                    .Select(r => new ClosureRequestDto(r.Status.ToString(), r.Reason, r.RequestedAtUtc, r.DecidedAtUtc, r.DecisionReason))
                    .FirstOrDefault(),
            };
    }

    public async Task<PagedResult<AccountSummaryDto>> ListAsync(AccountListCriteria criteria, CancellationToken cancellationToken)
    {
        var query = db.BankAccounts.AsNoTracking();

        if (!criteria.ScopeIsGlobal)
        {
            var scopeBranches = criteria.ScopeBranchCodes.Select(BranchReference.From).ToList();
            if (criteria.ScopeCustomerId is { } ownCustomerId)
            {
                var ownCustomer = new CustomerId(ownCustomerId);
                query = scopeBranches.Count == 0
                    ? query.Where(a => a.CustomerId == ownCustomer)
                    : query.Where(a => a.CustomerId == ownCustomer || scopeBranches.Contains(a.Branch));
            }
            else
            {
                query = query.Where(a => scopeBranches.Contains(a.Branch));
            }
        }

        if (criteria.Status is { } status)
        {
            query = query.Where(a => a.Status == status);
        }

        if (criteria.BranchCode is not null)
        {
            var branch = BranchReference.From(criteria.BranchCode);
            query = query.Where(a => a.Branch == branch);
        }

        if (criteria.CustomerId is { } customerFilter)
        {
            var customer = new CustomerId(customerFilter);
            query = query.Where(a => a.CustomerId == customer);
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(a => a.RequestedAtUtc)
            .ThenBy(a => a.Id)
            .Skip((criteria.Page - 1) * criteria.PageSize)
            .Take(criteria.PageSize)
            .Select(a => new { a.Id, a.AccountNumber, a.CustomerId, a.AccountTypeCode, a.Currency, a.Branch, a.Status, a.RequestedAtUtc })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(r => new AccountSummaryDto(r.Id.Value, r.AccountNumber.Masked, r.CustomerId.Value, r.AccountTypeCode, r.Currency.Code, r.Branch.Code, r.Status.ToString(), r.RequestedAtUtc))
            .ToList();
        return new PagedResult<AccountSummaryDto>(items, criteria.Page, criteria.PageSize, total);
    }

    public async Task<AccountStatusSnapshot?> FindSnapshotByNumberAsync(string accountNumber, CancellationToken cancellationToken)
    {
        AccountIdentifier number;
        try
        {
            number = AccountIdentifier.Parse(accountNumber);
        }
        catch (Banking.BuildingBlocks.Domain.DomainException)
        {
            return null;
        }

        var account = await db.BankAccounts.AsNoTracking().SingleOrDefaultAsync(a => a.AccountNumber == number, cancellationToken);
        return account is null ? null : ToSnapshot(account);
    }

    public async Task<IReadOnlyList<AccountStatusSnapshot>> ListSnapshotsAsync(AccountStatus? status, CancellationToken cancellationToken)
    {
        var query = db.BankAccounts.AsNoTracking();
        if (status is { } s)
        {
            query = query.Where(a => a.Status == s);
        }

        var accounts = await query.OrderBy(a => a.RequestedAtUtc).ToListAsync(cancellationToken);
        return accounts.Select(ToSnapshot).ToList();
    }

    public async Task<IReadOnlyList<AccountStatusSnapshot>> ListCustomerSnapshotsAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var customer = new CustomerId(customerId);
        var accounts = await db.BankAccounts.AsNoTracking().Where(a => a.CustomerId == customer).OrderBy(a => a.RequestedAtUtc).ToListAsync(cancellationToken);
        return accounts.Select(ToSnapshot).ToList();
    }

    public async Task<AccountStatistics> GetStatisticsAsync(DateTimeOffset sinceUtc, CancellationToken cancellationToken)
    {
        var byStatus = await db.BankAccounts.AsNoTracking()
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);
        var openedByBranch = await db.BankAccounts.AsNoTracking()
            .Where(a => a.ActivatedAtUtc != null && a.ActivatedAtUtc >= sinceUtc)
            .GroupBy(a => a.Branch)
            .Select(g => new { Branch = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var statusCounts = Enum.GetValues<AccountStatus>().ToDictionary(s => s.ToString(), s => byStatus.FirstOrDefault(x => x.Status == s)?.Count ?? 0);
        return new AccountStatistics(
            statusCounts.Values.Sum(),
            statusCounts,
            openedByBranch.Sum(x => x.Count),
            openedByBranch.ToDictionary(x => x.Branch.Code, x => x.Count),
            statusCounts[nameof(AccountStatus.PendingApproval)]);
    }

    public async Task<IReadOnlyList<ClosureQueueItemDto>> ListPendingClosuresAsync(IReadOnlyCollection<string>? branchCodes, int max, CancellationToken cancellationToken)
    {
        var accounts = db.BankAccounts.AsNoTracking();
        if (branchCodes is not null)
        {
            var branches = branchCodes.Select(BranchReference.From).ToList();
            accounts = accounts.Where(a => branches.Contains(a.Branch));
        }

        var rows = await accounts
            .SelectMany(a => a.ClosureRequests.Where(r => r.Status == ClosureRequestStatus.Pending), (a, r) => new { Account = a, r.Reason, r.RequestedAtUtc })
            .OrderBy(x => x.RequestedAtUtc)
            .Take(max)
            .ToListAsync(cancellationToken);
        return rows
            .Select(x => new ClosureQueueItemDto(
                x.Account.Id.Value, x.Account.AccountNumber.Masked, x.Account.CustomerId.Value, x.Account.AccountTypeCode,
                x.Account.Currency.Code, x.Account.Branch.Code, x.Reason, x.RequestedAtUtc))
            .ToList();
    }

    public async Task<IReadOnlyList<AccountTypeDto>> ListAccountTypesAsync(CancellationToken cancellationToken)
    {
        var types = await db.AccountTypes.AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.Name).ToListAsync(cancellationToken);
        return types.Select(t => new AccountTypeDto(t.Id, t.Name, t.Category.ToString())).ToList();
    }

    private static AccountStatusSnapshot ToSnapshot(BankAccount a) =>
        new(a.Id.Value, a.CustomerId.Value, a.Status.ToString(), a.Currency.Code, a.Branch.Code, a.Status == AccountStatus.Active)
        {
            MaskedAccountNumber = a.AccountNumber.Masked,
            AccountTypeCode = a.AccountTypeCode,
        };
}
