using System.Security.Cryptography;
using System.Text;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Application.DTOs;
using Banking.Modules.CustomerManagement.Domain.Auditing;
using Banking.Modules.CustomerManagement.Domain.Customers;
using Banking.Modules.CustomerManagement.Domain.Notifications;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Banking.Modules.CustomerManagement.Infrastructure.Persistence.Repositories;

internal sealed class CustomerRepository(CustomerManagementDbContext db) : ICustomerRepository
{
    public Task<Customer?> GetByIdAsync(Guid customerId, CancellationToken cancellationToken) =>
        db.Customers.Include(c => c.Addresses.Where(a => a.ValidToUtc == null)).SingleOrDefaultAsync(c => c.Id == customerId, cancellationToken);

    public Task<bool> NationalIdInUseAsync(string hash, Guid exceptCustomerId, CancellationToken cancellationToken) =>
        db.Customers.AnyAsync(c => c.NationalIdHash == hash && c.Id != exceptCustomerId, cancellationToken);

    public void Add(Customer customer) => db.Customers.Add(customer);
}

internal sealed class CustomerApplicationRepository(CustomerManagementDbContext db) : ICustomerApplicationRepository
{
    public Task<CustomerApplication?> GetByIdAsync(Guid applicationId, CancellationToken cancellationToken) =>
        db.Applications.Include(a => a.History).SingleOrDefaultAsync(a => a.Id == applicationId, cancellationToken);

    public Task<bool> HasOpenAsync(Guid customerId, CancellationToken cancellationToken) =>
        db.Applications.AnyAsync(a => a.CustomerId == customerId && a.Status <= ApplicationStatus.InformationRequested, cancellationToken);

    public void Add(CustomerApplication application) => db.Applications.Add(application);
}

internal sealed class CustomerDocumentRepository(CustomerManagementDbContext db) : ICustomerDocumentRepository
{
    public Task<CustomerDocument?> GetByIdAsync(Guid documentId, CancellationToken cancellationToken) =>
        db.Documents.SingleOrDefaultAsync(d => d.Id == documentId, cancellationToken);

    public async Task<IReadOnlyList<CustomerDocument>> ListAsync(Guid customerId, CancellationToken cancellationToken) =>
        await db.Documents.Where(d => d.CustomerId == customerId).OrderByDescending(d => d.UploadedAtUtc).ToListAsync(cancellationToken);

    public void Add(CustomerDocument document) => db.Documents.Add(document);
}

internal sealed class CustomerRelationshipRepository(CustomerManagementDbContext db) : ICustomerRelationshipRepository
{
    public Task<CustomerRelationship?> GetByIdAsync(Guid relationshipId, CancellationToken cancellationToken) =>
        db.Relationships.SingleOrDefaultAsync(r => r.Id == relationshipId, cancellationToken);

    public async Task<IReadOnlyList<CustomerRelationship>> ListCurrentAsync(Guid accountId, CancellationToken cancellationToken) =>
        await db.Relationships.Where(r => r.AccountId == accountId && r.EndedAtUtc == null).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CustomerRelationship>> ListAsync(Guid customerId, IReadOnlyCollection<Guid> accountIds, CancellationToken cancellationToken) =>
        await db.Relationships.AsNoTracking().Where(r => r.CustomerId == customerId || accountIds.Contains(r.AccountId)).ToListAsync(cancellationToken);

    public void Add(CustomerRelationship relationship) => db.Relationships.Add(relationship);
}

internal sealed class CustomerNotificationStore(CustomerManagementDbContext db) : ICustomerNotificationStore
{
    public void Add(CustomerNotification notification) => db.Notifications.Add(notification);

    public Task<bool> ExistsAsync(Guid sourceId, CancellationToken cancellationToken) =>
        db.Notifications.AnyAsync(n => n.SourceId == sourceId, cancellationToken);

    public async Task<CustomerNotificationsDto> ListLatestAsync(Guid customerId, int take, CancellationToken cancellationToken)
    {
        var rows = await db.Notifications.AsNoTracking()
            .Where(n => n.CustomerId == customerId).OrderByDescending(n => n.CreatedAtUtc).ThenByDescending(n => n.Id).Take(take)
            .ToListAsync(cancellationToken);
        return new CustomerNotificationsDto(
            rows.Count(n => n.ReadAtUtc is null),
            [.. rows.Select(n => new CustomerNotificationDto(n.Id, n.Kind.ToString(), n.RelatedId, n.Detail, n.CreatedAtUtc, n.ReadAtUtc is not null))]);
    }

    public Task MarkReadAsync(Guid customerId, IReadOnlyCollection<Guid> ids, DateTimeOffset nowUtc, CancellationToken cancellationToken) =>
        db.Notifications.Where(n => n.CustomerId == customerId && ids.Contains(n.Id) && n.ReadAtUtc == null)
            .ExecuteUpdateAsync(set => set.SetProperty(n => n.ReadAtUtc, nowUtc), cancellationToken);
}

internal sealed class CustomerAuditLogStore(CustomerManagementDbContext db) : ICustomerAuditLogStore
{
    public void Add(CustomerAuditLog entry) => db.AuditLogs.Add(entry);
}

internal sealed class CustomerManagementUnitOfWork(CustomerManagementDbContext db) : ICustomerManagementUnitOfWork
{
    private const int UniqueIndexViolation = 2601;
    private const int UniqueConstraintViolation = 2627;

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConflictException("The customer was changed by someone else. Reload and try again.", ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: UniqueIndexViolation or UniqueConstraintViolation })
        {
            // Two requests passed the same check at the same time: the unique index decides.
            throw new ConflictException("Someone else just made the same change. Reload and try again.", ex);
        }
    }
}

/// <summary>Bound from <c>Modules:CustomerManagement</c>.</summary>
public sealed class CustomerManagementOptions
{
    public const string SectionName = "Modules:CustomerManagement";

    /// <summary>Secret key for hashing identity numbers (HMAC-SHA256). Keep it in a secret store; never in appsettings outside Development.</summary>
    public string NationalIdHashKey { get; set; } = string.Empty;

    /// <summary>
    /// Secret key for encrypting uploaded documents (AES-256-GCM): base64 of 32 random bytes. Without it the API runs, but
    /// documents cannot be uploaded or opened (503). Losing it makes stored documents unreadable.
    /// </summary>
    public string DocumentEncryptionKey { get; set; } = string.Empty;
}

internal sealed class HmacNationalIdProtector(IOptions<CustomerManagementOptions> options) : INationalIdProtector
{
    public NationalIdentity Protect(string nationalId)
    {
        var normalised = nationalId.Trim().Replace("-", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(options.Value.NationalIdHashKey), Encoding.UTF8.GetBytes(normalised));
        return new NationalIdentity(Convert.ToHexString(hash), normalised[^4..]);
    }
}
