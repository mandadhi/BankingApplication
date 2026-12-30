using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.CustomerManagement.Application.DTOs;
using Banking.Modules.CustomerManagement.Contracts.Services;
using Banking.Modules.CustomerManagement.Domain.Auditing;
using Banking.Modules.CustomerManagement.Domain.Customers;
using Banking.Modules.CustomerManagement.Domain.Notifications;

namespace Banking.Modules.CustomerManagement.Application.Abstractions;

public interface ICustomerRepository
{
    /// <summary>The customer with their current mailing address. KYC history is not loaded.</summary>
    Task<Customer?> GetByIdAsync(Guid customerId, CancellationToken cancellationToken);

    Task<bool> NationalIdInUseAsync(string hash, Guid exceptCustomerId, CancellationToken cancellationToken);

    void Add(Customer customer);
}

public interface ICustomerApplicationRepository
{
    Task<CustomerApplication?> GetByIdAsync(Guid applicationId, CancellationToken cancellationToken);

    Task<bool> HasOpenAsync(Guid customerId, CancellationToken cancellationToken);

    void Add(CustomerApplication application);
}

public interface ICustomerDocumentRepository
{
    Task<CustomerDocument?> GetByIdAsync(Guid documentId, CancellationToken cancellationToken);

    /// <summary>All documents of a customer, newest first, tracked.</summary>
    Task<IReadOnlyList<CustomerDocument>> ListAsync(Guid customerId, CancellationToken cancellationToken);

    void Add(CustomerDocument document);
}

/// <summary>
/// Encrypted storage for uploaded files. Files are only reachable through this port: there is no path or URL to them.
/// Throws <see cref="Banking.BuildingBlocks.Application.Exceptions.DependencyUnavailableException"/> when no key is configured.
/// </summary>
public interface IDocumentVault
{
    /// <summary>Adds the encrypted file to the current unit of work, so it is stored together with its metadata.</summary>
    void Store(Guid documentId, byte[] content);

    Task<byte[]> ReadAsync(Guid documentId, CancellationToken cancellationToken);
}

public interface ICustomerRelationshipRepository
{
    Task<CustomerRelationship?> GetByIdAsync(Guid relationshipId, CancellationToken cancellationToken);

    /// <summary>Current joint holders of an account, tracked.</summary>
    Task<IReadOnlyList<CustomerRelationship>> ListCurrentAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>Current and ended relationships in which the customer is a joint holder, or of the given accounts.</summary>
    Task<IReadOnlyList<CustomerRelationship>> ListAsync(Guid customerId, IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken);

    void Add(CustomerRelationship relationship);
}

public interface ICustomerNotificationStore
{
    void Add(CustomerNotification notification);

    Task<bool> ExistsAsync(Guid sourceId, CancellationToken cancellationToken);

    Task<CustomerNotificationsDto> ListLatestAsync(Guid customerId, int take, CancellationToken cancellationToken);

    /// <summary>Takes effect at once, outside the unit of work.</summary>
    Task MarkReadAsync(Guid customerId, IReadOnlyCollection<Guid> ids, DateTimeOffset nowUtc, CancellationToken cancellationToken);
}

public interface ICustomerAuditLogStore
{
    void Add(CustomerAuditLog entry);
}

/// <summary>
/// Commits the module's changes in one database transaction. A stale row or a broken uniqueness rule becomes a
/// <see cref="Banking.BuildingBlocks.Application.Exceptions.ConflictException"/>.
/// </summary>
public interface ICustomerManagementUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>Read side: no-tracking projections.</summary>
public interface ICustomerQueries
{
    Task<CustomerProfileDto?> GetProfileAsync(Guid customerId, CancellationToken cancellationToken);

    Task<PagedResult<CustomerSummaryDto>> ListAsync(CustomerListCriteria criteria, CancellationToken cancellationToken);

    /// <summary>Full and display name per customer; unknown ids are left out.</summary>
    Task<IReadOnlyDictionary<Guid, CustomerName>> GetNamesAsync(IReadOnlyCollection<Guid> customerIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<CustomerKycRecord>> ListKycRecordsAsync(Guid customerId, CancellationToken cancellationToken);

    Task<PagedResult<CustomerApplication>> ListApplicationsAsync(ApplicationListCriteria criteria, CancellationToken cancellationToken);

    Task<PagedResult<CustomerAuditDto>> ListAuditAsync(Guid customerId, int page, int pageSize, CancellationToken cancellationToken);

    Task<CustomerSnapshot?> GetSnapshotAsync(Guid customerId, bool requireOnboarding, CancellationToken cancellationToken);

    Task<CustomerStatistics> GetStatisticsAsync(DateTimeOffset sinceUtc, CancellationToken cancellationToken);
}

public sealed record CustomerName(string FullName, string DisplayName, string CustomerNumber);

public enum CustomerSort
{
    Name = 1,
    Registered = 2,
    Number = 3,
}

/// <summary>
/// <c>Search</c>: part of the name, email, phone or customer number, or a whole customer id. <c>KycStatus</c> takes expiry into
/// account. <c>KycExpiresBy</c>: verified customers whose verification ends on or before this day. Registration days are UTC
/// and inclusive.
/// </summary>
public sealed record CustomerListCriteria(
    string? Search,
    CustomerStatus? Status,
    KycStatus? KycStatus,
    DateOnly? KycExpiresBy,
    DateOnly? RegisteredFrom,
    DateOnly? RegisteredTo,
    CustomerSort Sort,
    bool Descending,
    int Page,
    int PageSize);

/// <summary>Scope fields come from the caller's access scope, never from the request.</summary>
public sealed record ApplicationListCriteria(
    bool ScopeIsGlobal,
    Guid? ScopeCustomerId,
    IReadOnlyCollection<string> ScopeBranchCodes,
    ApplicationStatus? Status,
    Guid? CustomerId,
    int Page,
    int PageSize);

/// <summary>Reduces a national identity number to a keyed hash and its last four characters.</summary>
public interface INationalIdProtector
{
    NationalIdentity Protect(string nationalId);
}
