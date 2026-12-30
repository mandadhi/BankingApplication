using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Domain.Auditing;
using Banking.Modules.CustomerManagement.Domain.Customers;

namespace Banking.Modules.CustomerManagement.Application.Services;

/// <summary>Adds audit rows to the current unit of work, so an action and its record are saved together or not at all.</summary>
internal sealed class CustomerAuditWriter(ICustomerAuditLogStore store, ICurrentUser currentUser, ICorrelationContext correlation, TimeProvider time)
{
    public string Actor => currentUser.SubjectId ?? Customer.SystemActor;

    public void Record(CustomerAuditAction action, Guid customerId, Guid? relatedId = null, string? details = null, string? actor = null) =>
        store.Add(new CustomerAuditLog(action, customerId, relatedId, details, actor ?? Actor, correlation.CorrelationId, time.GetUtcNow()));
}
