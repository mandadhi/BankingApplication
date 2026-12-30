using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Application.Authorization;
using Banking.Modules.CustomerManagement.Application.DTOs;
using Banking.Modules.CustomerManagement.Application.Features.Customers;
using Banking.Modules.CustomerManagement.Application.Services;
using Banking.Modules.CustomerManagement.Domain.Auditing;
using Banking.Modules.CustomerManagement.Domain.Customers;
using FluentValidation;
using MediatR;

namespace Banking.Modules.CustomerManagement.Application.Features.Relationships;

/// <summary>Holders of every account the customer holds alone or jointly, including ended joint holdings.</summary>
[RequiresPermission(CustomerPermissions.View)]
public sealed record ListRelationshipsQuery(Guid CustomerId) : IQuery<IReadOnlyList<CustomerRelationshipDto>>;

/// <summary>Makes the customer a secondary holder of someone else's account.</summary>
[RequiresPermission(CustomerPermissions.Manage)]
public sealed record AddJointHolderCommand(Guid CustomerId, Guid AccountId) : ICommand<IReadOnlyList<CustomerRelationshipDto>>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => CustomerId.ToString();
}

[RequiresPermission(CustomerPermissions.Manage)]
public sealed record EndRelationshipCommand(Guid RelationshipId, string Reason) : ICommand, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => RelationshipId.ToString();
}

internal sealed class JointHoldersHandler(
    CustomerAccess access,
    IAccountModuleApi accounts,
    ICustomerRelationshipRepository relationships,
    ICustomerQueries queries,
    ICustomerManagementUnitOfWork unitOfWork,
    CustomerAuditWriter audit,
    TimeProvider time)
    : IRequestHandler<ListRelationshipsQuery, IReadOnlyList<CustomerRelationshipDto>>,
      IRequestHandler<AddJointHolderCommand, IReadOnlyList<CustomerRelationshipDto>>,
      IRequestHandler<EndRelationshipCommand>
{
    public async Task<IReadOnlyList<CustomerRelationshipDto>> Handle(ListRelationshipsQuery query, CancellationToken cancellationToken)
    {
        await access.RequireVisibleAsync(query.CustomerId, cancellationToken);
        return await PresentAsync(query.CustomerId, cancellationToken);
    }

    public async Task<IReadOnlyList<CustomerRelationshipDto>> Handle(AddJointHolderCommand command, CancellationToken cancellationToken)
    {
        // The account decides the branch; the new holder may be a customer of any branch.
        var account = await RequireAccountAsync(command.AccountId, cancellationToken);
        if ((await access.GetScopeAsync(cancellationToken)).CustomerId == command.CustomerId)
        {
            throw new ForbiddenAccessException("You cannot make decisions about your own customer record.");
        }

        var holder = await access.RequireVisibleAsync(command.CustomerId, cancellationToken);
        if (account.Status != "Active")
        {
            throw new DomainException(CustomerErrors.InvalidHolder, "Joint holders can only be added to an active account.");
        }

        if ((await relationships.ListCurrentAsync(account.AccountId, cancellationToken)).Any(r => r.CustomerId == holder.Id))
        {
            throw new ConflictException("customer.already_joint_holder", "This customer is already a joint holder of the account.");
        }

        relationships.Add(CustomerRelationship.AddJointHolder(holder, account.AccountId, account.CustomerId, audit.Actor, time.GetUtcNow()));
        audit.Record(CustomerAuditAction.JointHolderAdded, holder.Id, account.AccountId, $"Account {account.MaskedAccountNumber}");
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return await PresentAsync(holder.Id, cancellationToken);
    }

    public async Task Handle(EndRelationshipCommand command, CancellationToken cancellationToken)
    {
        var relationship = await relationships.GetByIdAsync(command.RelationshipId, cancellationToken) ?? throw new NotFoundException("Relationship", command.RelationshipId);
        var account = await RequireAccountAsync(relationship.AccountId, cancellationToken);
        relationship.End(command.Reason, audit.Actor, time.GetUtcNow());
        audit.Record(CustomerAuditAction.JointHolderRemoved, relationship.CustomerId, relationship.AccountId, $"Account {account.MaskedAccountNumber}");
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<AccountStatusSnapshot> RequireAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var account = await accounts.GetAccountStatusAsync(accountId, cancellationToken);
        return account is not null && (await access.GetScopeAsync(cancellationToken)).CanAccessBranch(account.BranchCode)
            ? account
            : throw new NotFoundException("Account", accountId);
    }

    private async Task<IReadOnlyList<CustomerRelationshipDto>> PresentAsync(Guid customerId, CancellationToken cancellationToken)
    {
        var scope = await access.GetScopeAsync(cancellationToken);
        var own = await accounts.ListCustomerAccountsAsync(customerId, cancellationToken);
        var joint = await relationships.ListAsync(customerId, [.. own.Select(a => a.AccountId)], cancellationToken);
        var visible = own.ToDictionary(a => a.AccountId);
        foreach (var id in joint.Select(r => r.AccountId).Where(id => !visible.ContainsKey(id)).Distinct().ToList())
        {
            if (await accounts.GetAccountStatusAsync(id, cancellationToken) is { } account)
            {
                visible.Add(id, account);
            }
        }

        visible = visible.Where(a => scope.MaySee(customerId, a.Value)).ToDictionary();

        // Someone who used to be a joint holder sees that they were, not who holds the account now.
        var current = visible.Values.Where(a => scope.CustomerId is null || a.CustomerId == customerId || joint.Any(r => r.AccountId == a.AccountId && r.CustomerId == customerId && r.EndedAtUtc is null));
        var names = await queries.GetNamesAsync([.. visible.Values.Select(a => a.CustomerId).Concat(joint.Select(r => r.CustomerId)).Distinct()], cancellationToken);
        string Name(Guid id) => !names.TryGetValue(id, out var name) ? "Unknown" : scope.CustomerId is null || id == customerId ? name.FullName : name.DisplayName;

        var rows = current.Select(a => new CustomerRelationshipDto(
            null, a.AccountId, a.MaskedAccountNumber, a.CustomerId, Name(a.CustomerId), nameof(HolderRole.Primary), null, null, null, null, null));
        var forStaff = scope.CustomerId is null;
        return
        [
            .. rows.Concat(joint.Where(r => visible.ContainsKey(r.AccountId)).Select(r => new CustomerRelationshipDto(
                    r.Id, r.AccountId, visible[r.AccountId].MaskedAccountNumber, r.CustomerId, Name(r.CustomerId), nameof(HolderRole.Secondary),
                    r.StartedAtUtc, forStaff ? r.StartedBy : null, r.EndedAtUtc, forStaff ? r.EndedBy : null, r.EndReason)))
                .OrderBy(r => r.MaskedAccountNumber, StringComparer.Ordinal).ThenBy(r => r.RelationshipId is not null).ThenBy(r => r.StartedAtUtc),
        ];
    }
}

internal sealed class AddJointHolderValidator : AbstractValidator<AddJointHolderCommand>
{
    public AddJointHolderValidator() => RuleFor(c => c.AccountId).NotEmpty();
}

internal sealed class EndRelationshipValidator : AbstractValidator<EndRelationshipCommand>
{
    public EndRelationshipValidator() => RuleFor(c => c.Reason).NotEmpty().MaximumLength(CustomerRelationship.MaxReasonLength);
}
