using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Application.DTOs;
using Banking.Modules.CustomerManagement.Contracts.Services;
using Banking.Modules.CustomerManagement.Domain.Customers;
using Microsoft.EntityFrameworkCore;

namespace Banking.Modules.CustomerManagement.Infrastructure.Persistence.Repositories;

internal sealed class CustomerQueries(CustomerManagementDbContext db, TimeProvider time) : ICustomerQueries
{
    private DateOnly Today => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    public async Task<CustomerProfileDto?> GetProfileAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var c = await db.Customers.AsNoTracking().Include(x => x.Addresses.Where(a => a.ValidToUtc == null)).SingleOrDefaultAsync(x => x.Id == customerId, cancellationToken);
        return c is null
            ? null
            : new CustomerProfileDto(
                c.Id, c.FirstName, c.LastName, c.FullName, c.Email, c.Phone, c.DateOfBirth, c.AddressLine, c.City, c.PostalCode,
                c.Country, "••••" + c.NationalIdLast4, c.Occupation, c.EffectiveKycStatus(Today).ToString(), c.CreatedAtUtc, c.UpdatedAtUtc)
            {
                CustomerNumber = c.CustomerNumber,
                Status = c.Status.ToString(),
                HomeBranchCode = c.HomeBranchCode,
                KycExpiresOn = c.KycExpiresOn,
                MailingAddress = c.MailingAddress?.ToPostalAddress(),
            };
    }

    public async Task<PagedResult<CustomerSummaryDto>> ListAsync(CustomerListCriteria criteria, CancellationToken cancellationToken)
    {
        var query = Filter(db.Customers.AsNoTracking(), criteria);
        var total = await query.CountAsync(cancellationToken);
        var rows = await Sort(query, criteria.Sort, criteria.Descending)
            .Skip((criteria.Page - 1) * criteria.PageSize).Take(criteria.PageSize)
            .ToListAsync(cancellationToken);
        var items = rows.Select(c => new CustomerSummaryDto(c.Id, c.FullName, c.Email, c.Phone, c.EffectiveKycStatus(Today).ToString(), c.CreatedAtUtc)
        {
            CustomerNumber = c.CustomerNumber,
            Status = c.Status.ToString(),
            KycExpiresOn = c.KycExpiresOn,
        }).ToList();
        return new PagedResult<CustomerSummaryDto>(items, criteria.Page, criteria.PageSize, total);
    }

    public async Task<IReadOnlyDictionary<Guid, CustomerName>> GetNamesAsync(IReadOnlyCollection<Guid> customerIds, CancellationToken cancellationToken)
    {
        var rows = await db.Customers.AsNoTracking().Where(c => customerIds.Contains(c.Id)).ToListAsync(cancellationToken);
        return rows.ToDictionary(c => c.Id, c => new CustomerName(c.FullName, c.DisplayName, c.CustomerNumber));
    }

    public async Task<IReadOnlyList<CustomerKycRecord>> ListKycRecordsAsync(Guid customerId, CancellationToken cancellationToken) =>
        await db.KycRecords.AsNoTracking().Where(r => r.CustomerId == customerId).OrderByDescending(r => r.DecidedAtUtc).ToListAsync(cancellationToken);

    public async Task<PagedResult<CustomerApplication>> ListApplicationsAsync(ApplicationListCriteria criteria, CancellationToken cancellationToken)
    {
        var query = db.Applications.AsNoTracking();
        if (!criteria.ScopeIsGlobal)
        {
            query = query.Where(a => a.CustomerId == criteria.ScopeCustomerId || criteria.ScopeBranchCodes.Contains(a.BranchCode));
        }

        if (criteria.Status is { } status)
        {
            query = query.Where(a => a.Status == status);
        }

        if (criteria.CustomerId is { } customer)
        {
            query = query.Where(a => a.CustomerId == customer);
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(a => a.SubmittedAtUtc).ThenBy(a => a.Id)
            .Skip((criteria.Page - 1) * criteria.PageSize).Take(criteria.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<CustomerApplication>(rows, criteria.Page, criteria.PageSize, total);
    }

    public async Task<PagedResult<CustomerAuditDto>> ListAuditAsync(Guid customerId, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = db.AuditLogs.AsNoTracking().Where(a => a.CustomerId == customerId);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(a => a.OccurredAtUtc).ThenByDescending(a => a.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedResult<CustomerAuditDto>(
            [.. rows.Select(a => new CustomerAuditDto(a.Action.ToString(), a.RelatedId, a.Details, a.Actor, a.CorrelationId, a.OccurredAtUtc))], page, pageSize, total);
    }

    public async Task<CustomerSnapshot?> GetSnapshotAsync(Guid customerId, bool requireOnboarding, CancellationToken cancellationToken)
    {
        var c = await db.Customers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == customerId, cancellationToken);
        return c is null
            ? null
            : new CustomerSnapshot(c.Id, c.FullName, c.DisplayName, c.EffectiveKycStatus(Today).ToString(), c.IsEligibleForProducts(requireOnboarding, Today))
            {
                Status = c.Status.ToString(),
            };
    }

    public async Task<CustomerStatistics> GetStatisticsAsync(DateTimeOffset sinceUtc, CancellationToken cancellationToken)
    {
        var today = Today;
        var total = await db.Customers.CountAsync(cancellationToken);
        var recent = await db.Customers.CountAsync(c => c.CreatedAtUtc >= sinceUtc, cancellationToken);
        var verified = await db.Customers.CountAsync(c => c.KycStatus == KycStatus.Verified && (c.KycExpiresOn == null || c.KycExpiresOn >= today), cancellationToken);
        return new CustomerStatistics(total, recent, verified);
    }

    private IQueryable<Customer> Filter(IQueryable<Customer> query, CustomerListCriteria criteria)
    {
        var today = Today;
        if (Guid.TryParse(criteria.Search, out var id))
        {
            query = query.Where(c => c.Id == id);
        }
        else if (criteria.Search is { Length: > 0 } search)
        {
            query = query.Where(c =>
                (c.FirstName + " " + c.LastName).Contains(search) || c.Email.Contains(search) || c.Phone.Contains(search) || c.CustomerNumber.Contains(search));
        }

        if (criteria.Status is { } status)
        {
            query = query.Where(c => c.Status == status);
        }

        // Expired is never stored: it is a verification whose last day has passed.
        query = criteria.KycStatus switch
        {
            null => query,
            KycStatus.Verified => query.Where(c => c.KycStatus == KycStatus.Verified && (c.KycExpiresOn == null || c.KycExpiresOn >= today)),
            KycStatus.Expired => query.Where(c => c.KycStatus == KycStatus.Verified && c.KycExpiresOn < today),
            { } kyc => query.Where(c => c.KycStatus == kyc),
        };

        if (criteria.KycExpiresBy is { } expiresBy)
        {
            query = query.Where(c => c.KycExpiresOn <= expiresBy);
        }

        if (criteria.RegisteredFrom is { } from)
        {
            var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            query = query.Where(c => c.CreatedAtUtc >= start);
        }

        if (criteria.RegisteredTo is { } to)
        {
            var end = new DateTimeOffset(to.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).AddDays(1);
            query = query.Where(c => c.CreatedAtUtc < end);
        }

        return query;
    }

    private static IOrderedQueryable<Customer> Sort(IQueryable<Customer> query, CustomerSort sort, bool descending) => (sort, descending) switch
    {
        (CustomerSort.Registered, false) => query.OrderBy(c => c.CreatedAtUtc).ThenBy(c => c.Id),
        (CustomerSort.Registered, true) => query.OrderByDescending(c => c.CreatedAtUtc).ThenBy(c => c.Id),
        (CustomerSort.Number, false) => query.OrderBy(c => c.CustomerNumber),
        (CustomerSort.Number, true) => query.OrderByDescending(c => c.CustomerNumber),
        (_, true) => query.OrderByDescending(c => c.LastName).ThenByDescending(c => c.FirstName).ThenBy(c => c.Id),
        _ => query.OrderBy(c => c.LastName).ThenBy(c => c.FirstName).ThenBy(c => c.Id),
    };
}
