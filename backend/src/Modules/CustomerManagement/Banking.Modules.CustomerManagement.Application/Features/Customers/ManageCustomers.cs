using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Application.Authorization;
using Banking.Modules.CustomerManagement.Application.DTOs;
using Banking.Modules.CustomerManagement.Application.Services;
using Banking.Modules.CustomerManagement.Domain.Auditing;
using Banking.Modules.CustomerManagement.Domain.Customers;
using FluentValidation;
using MediatR;

namespace Banking.Modules.CustomerManagement.Application.Features.Customers;

/// <summary>An employee registers someone at the branch. The person is a prospect until their application is approved.</summary>
[RequiresPermission(CustomerPermissions.Register)]
public sealed record RegisterCustomerCommand(
    string BranchCode,
    string FirstName,
    string LastName,
    string Email,
    string Phone,
    DateOnly DateOfBirth,
    string AddressLine,
    string City,
    string PostalCode,
    string Country,
    string? NationalId,
    string Occupation) : ICommand<CustomerProfileDto>, ICustomerDetails;

/// <summary>An employee changes a customer's details. Tellers: only while the customer is a prospect.</summary>
[RequiresPermission(CustomerPermissions.Register)]
public sealed record UpdateCustomerCommand(
    Guid CustomerId,
    string FirstName,
    string LastName,
    string Email,
    string Phone,
    DateOnly DateOfBirth,
    string AddressLine,
    string City,
    string PostalCode,
    string Country,
    string? NationalId,
    string Occupation) : ICommand<CustomerProfileDto>, ICustomerDetails, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => CustomerId.ToString();
}

/// <summary>Sets the mailing address; null sends mail to the residential address again.</summary>
[RequiresPermission(CustomerPermissions.Contribute)]
public sealed record SetMailingAddressCommand(Guid CustomerId, PostalAddress? Address) : ICommand<CustomerProfileDto>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => CustomerId.ToString();
}

/// <summary>Suspends, reinstates or closes a customer.</summary>
[RequiresPermission(CustomerPermissions.Manage)]
public sealed record ChangeCustomerStatusCommand(Guid CustomerId, CustomerStatus Status, string Reason) : ICommand<CustomerProfileDto>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => CustomerId.ToString();
}

internal sealed class ManageCustomersHandler(
    ICurrentUser currentUser,
    CustomerAccess access,
    ICustomerRepository customers,
    ICustomerApplicationRepository applications,
    ICustomerRelationshipRepository relationships,
    ICustomerQueries queries,
    IAccountModuleApi accounts,
    INationalIdProtector protector,
    ICustomerManagementUnitOfWork unitOfWork,
    CustomerAuditWriter audit,
    TimeProvider time)
    : IRequestHandler<RegisterCustomerCommand, CustomerProfileDto>,
      IRequestHandler<UpdateCustomerCommand, CustomerProfileDto>,
      IRequestHandler<SetMailingAddressCommand, CustomerProfileDto>,
      IRequestHandler<ChangeCustomerStatusCommand, CustomerProfileDto>
{
    public async Task<CustomerProfileDto> Handle(RegisterCustomerCommand command, CancellationToken cancellationToken)
    {
        var branch = command.BranchCode.ToUpperInvariant();
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        if (!scope.CanAccessBranch(branch))
        {
            throw new ForbiddenAccessException("You can only register customers at branches you are assigned to.");
        }

        var id = Guid.CreateVersion7();
        var identity = await command.ProtectIdentityAsync(id, protector, customers, cancellationToken);
        var customer = Customer.Register(id, command.ToDomain(), identity.Require(), time.GetUtcNow());
        customer.AssignHomeBranch(branch);
        customers.Add(customer);
        audit.Record(CustomerAuditAction.Registered, id, details: $"Branch {branch}");
        return await SaveAsync(id, cancellationToken);
    }

    public async Task<CustomerProfileDto> Handle(UpdateCustomerCommand command, CancellationToken cancellationToken)
    {
        var customer = await access.RequireServedByStaffAsync(command.CustomerId, cancellationToken);
        RequireMayEdit(customer);
        var identity = await command.ProtectIdentityAsync(customer.Id, protector, customers, cancellationToken);
        var wasVerified = customer.KycStatus == KycStatus.Verified;
        var changed = customer.Update(command.ToDomain(), identity, audit.Actor, atBranch: true, time.GetUtcNow());
        if (changed.Count > 0)
        {
            audit.Record(CustomerAuditAction.ProfileUpdated, customer.Id, details: string.Join(", ", changed));
        }

        if (wasVerified && customer.KycStatus != KycStatus.Verified)
        {
            audit.Record(CustomerAuditAction.KycReset, customer.Id, details: nameof(KycBasis.DetailsChanged));
        }

        return await SaveAsync(customer.Id, cancellationToken);
    }

    public async Task<CustomerProfileDto> Handle(SetMailingAddressCommand command, CancellationToken cancellationToken)
    {
        var customer = await access.RequireServedAsync(command.CustomerId, cancellationToken);
        if ((await currentUser.GetAccessScopeAsync(cancellationToken)).CustomerId != customer.Id)
        {
            RequireMayEdit(customer);
        }

        if (customer.SetMailingAddress(command.Address, time.GetUtcNow()))
        {
            audit.Record(CustomerAuditAction.MailingAddressChanged, customer.Id, details: command.Address is null ? "Removed" : "Set");
        }

        return await SaveAsync(customer.Id, cancellationToken);
    }

    public async Task<CustomerProfileDto> Handle(ChangeCustomerStatusCommand command, CancellationToken cancellationToken)
    {
        var customer = await access.RequireServedByStaffAsync(command.CustomerId, cancellationToken);
        if (command.Status == CustomerStatus.Closed)
        {
            await EnsureNothingOpenAsync(customer, cancellationToken);
        }

        var before = customer.Status;
        customer.ChangeStatus(command.Status, time.GetUtcNow());
        audit.Record(CustomerAuditAction.StatusChanged, customer.Id, details: $"{before} -> {customer.Status}: {command.Reason.Trim()}");
        return await SaveAsync(customer.Id, cancellationToken);
    }

    private void RequireMayEdit(Customer customer)
    {
        if (customer.Status != CustomerStatus.Prospect && !currentUser.HasPermission(CustomerPermissions.Manage))
        {
            throw new ForbiddenAccessException("Only a branch manager or administrator can change an existing customer's details.");
        }
    }

    private async Task EnsureNothingOpenAsync(Customer customer, CancellationToken cancellationToken)
    {
        var owned = await accounts.ListCustomerAccountsAsync(customer.Id, cancellationToken);
        var joint = await relationships.ListAsync(customer.Id, [], cancellationToken);
        if (owned.Any(a => a.Status is not ("Closed" or "Rejected")) || joint.Any(r => r.EndedAtUtc is null))
        {
            throw new DomainException(CustomerErrors.HasOpenAccounts, "Close the customer's accounts and end their joint holdings first.");
        }

        if (await applications.HasOpenAsync(customer.Id, cancellationToken))
        {
            throw new DomainException(CustomerErrors.HasOpenApplication, "Decide on or withdraw the customer's open application first.");
        }
    }

    private async Task<CustomerProfileDto> SaveAsync(Guid customerId, CancellationToken cancellationToken)
    {
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await queries.GetProfileAsync(customerId, cancellationToken))!;
    }
}

internal sealed class RegisterCustomerValidator : CustomerDetailsValidator<RegisterCustomerCommand>
{
    public RegisterCustomerValidator()
    {
        RuleFor(c => c.BranchCode).BranchCode();
        RuleFor(c => c.NationalId).NotEmpty();
    }
}

internal sealed class UpdateCustomerValidator : CustomerDetailsValidator<UpdateCustomerCommand>;

internal sealed class SetMailingAddressValidator : AbstractValidator<SetMailingAddressCommand>
{
    public SetMailingAddressValidator() => When(c => c.Address is not null, () =>
    {
        RuleFor(c => c.Address!.AddressLine).NotEmpty().MaximumLength(200).OverridePropertyName("addressLine");
        RuleFor(c => c.Address!.City).NotEmpty().MaximumLength(100).OverridePropertyName("city");
        RuleFor(c => c.Address!.PostalCode).NotEmpty().MaximumLength(20).OverridePropertyName("postalCode");
        RuleFor(c => c.Address!.Country).NotEmpty().MaximumLength(100).OverridePropertyName("country");
    });
}

internal sealed class ChangeCustomerStatusValidator : AbstractValidator<ChangeCustomerStatusCommand>
{
    public ChangeCustomerStatusValidator()
    {
        RuleFor(c => c.Status).IsInEnum().NotEqual(CustomerStatus.Prospect);
        RuleFor(c => c.Reason).NotEmpty().MaximumLength(500);
    }
}
