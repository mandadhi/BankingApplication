using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Settings;
using Banking.BuildingBlocks.Contracts;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Contracts.IntegrationEvents;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Application.Services;
using Banking.Modules.CustomerManagement.Contracts.IntegrationEvents;
using Banking.Modules.CustomerManagement.Domain.Auditing;
using Banking.Modules.CustomerManagement.Domain.Customers;

namespace Banking.Modules.CustomerManagement.Application.IntegrationEvents;

public sealed class CustomerIntegrationEventMapper : IIntegrationEventMapper
{
    public IIntegrationEvent? Map(IDomainEvent domainEvent) => domainEvent switch
    {
        CustomerRegisteredDomainEvent e => new CustomerRegisteredIntegrationEvent(e.EventId, e.OccurredOnUtc, e.CustomerId),
        CustomerVerifiedDomainEvent e => new CustomerVerifiedIntegrationEvent(e.EventId, e.OccurredOnUtc, e.CustomerId),
        CustomerStatusChangedDomainEvent e => new CustomerStatusChangedIntegrationEvent(e.EventId, e.OccurredOnUtc, e.CustomerId, e.Status.ToString()),
        _ => null,
    };
}

/// <summary>
/// Unless the bank requires onboarding first, approving a customer's account also completes their KYC and activates
/// them. Idempotent: a verified, active customer is left alone.
/// </summary>
internal sealed class VerifyCustomerOnAccountActivated(
    ICustomerRepository customers, ICustomerManagementUnitOfWork unitOfWork, CustomerAuditWriter audit, IBankSettings settings)
    : IIntegrationEventHandler<AccountActivatedIntegrationEvent>
{
    public async Task HandleAsync(AccountActivatedIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        if (await settings.GetBooleanAsync(CustomerSettings.RequireOnboarding, cancellationToken))
        {
            return;
        }

        var customer = await customers.GetByIdAsync(integrationEvent.CustomerId, cancellationToken);
        if (customer is null)
        {
            return;
        }

        var actor = integrationEvent.ActedBy ?? Customer.SystemActor;
        if (customer.KycStatus == KycStatus.Pending)
        {
            customer.MarkVerified(integrationEvent.OccurredOnUtc, actor);
            audit.Record(CustomerAuditAction.KycVerified, customer.Id, integrationEvent.AccountId, nameof(KycBasis.AccountApproval), actor);
        }

        if (customer.Status == CustomerStatus.Prospect && customer.KycStatus == KycStatus.Verified)
        {
            customer.Activate(integrationEvent.OccurredOnUtc);
            audit.Record(CustomerAuditAction.StatusChanged, customer.Id, integrationEvent.AccountId, "Prospect -> Active: account approved", actor);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>A closed account has no joint holders any more. Idempotent: only current relationships are ended.</summary>
internal sealed class EndRelationshipsOnAccountClosed(
    ICustomerRelationshipRepository relationships, ICustomerManagementUnitOfWork unitOfWork, CustomerAuditWriter audit)
    : IIntegrationEventHandler<AccountClosedIntegrationEvent>
{
    public async Task HandleAsync(AccountClosedIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        foreach (var relationship in await relationships.ListCurrentAsync(integrationEvent.AccountId, cancellationToken))
        {
            relationship.End("Account closed", Customer.SystemActor, integrationEvent.OccurredOnUtc);
            audit.Record(CustomerAuditAction.JointHolderRemoved, relationship.CustomerId, relationship.AccountId, "Account closed", Customer.SystemActor);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
