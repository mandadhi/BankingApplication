using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Application.Authorization;
using Banking.Modules.CustomerManagement.Application.DTOs;
using Banking.Modules.CustomerManagement.Application.Services;
using Banking.Modules.CustomerManagement.Domain.Auditing;
using Banking.Modules.CustomerManagement.Domain.Customers;
using MediatR;

namespace Banking.Modules.CustomerManagement.Application.Features.Customers;

/// <summary>The signed-in customer's own profile. 404 until they have filled it in.</summary>
[RequiresPermission(CustomerPermissions.Self)]
public sealed record GetMyProfileQuery : IQuery<CustomerProfileDto>;

/// <summary>Creates or updates the signed-in customer's profile (the "personal details" step of onboarding).</summary>
[RequiresPermission(CustomerPermissions.Self)]
public sealed record UpdateMyProfileCommand(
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

internal sealed class GetMyProfileHandler(ICurrentUser currentUser, ICustomerQueries queries) : IRequestHandler<GetMyProfileQuery, CustomerProfileDto>
{
    public async Task<CustomerProfileDto> Handle(GetMyProfileQuery request, CancellationToken cancellationToken)
    {
        var customerId = await OwnCustomer.ResolveAsync(currentUser, cancellationToken);
        return await queries.GetProfileAsync(customerId, cancellationToken) ?? throw new NotFoundException("Your profile has not been completed yet.");
    }
}

internal sealed class UpdateMyProfileHandler(
    ICurrentUser currentUser,
    ICustomerRepository customers,
    ICustomerQueries queries,
    INationalIdProtector protector,
    ICustomerManagementUnitOfWork unitOfWork,
    CustomerAuditWriter audit,
    TimeProvider time) : IRequestHandler<UpdateMyProfileCommand, CustomerProfileDto>
{
    public async Task<CustomerProfileDto> Handle(UpdateMyProfileCommand command, CancellationToken cancellationToken)
    {
        var customerId = await OwnCustomer.ResolveAsync(currentUser, cancellationToken);
        var identity = await command.ProtectIdentityAsync(customerId, protector, customers, cancellationToken);
        var now = time.GetUtcNow();
        var customer = await customers.GetByIdAsync(customerId, cancellationToken);
        if (customer is null)
        {
            customers.Add(Customer.Register(customerId, command.ToDomain(), identity.Require(), now));
            audit.Record(CustomerAuditAction.Registered, customerId, details: "Online");
        }
        else
        {
            var changed = customer.Update(command.ToDomain(), identity, audit.Actor, atBranch: false, now);
            if (changed.Count > 0)
            {
                audit.Record(CustomerAuditAction.ProfileUpdated, customerId, details: string.Join(", ", changed));
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await queries.GetProfileAsync(customerId, cancellationToken))!;
    }
}

internal sealed class UpdateMyProfileValidator : CustomerDetailsValidator<UpdateMyProfileCommand>;

internal static class OwnCustomer
{
    public static async Task<Guid> ResolveAsync(ICurrentUser currentUser, CancellationToken cancellationToken)
    {
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        return scope.CustomerId ?? throw new ForbiddenAccessException("Your sign-in is not linked to a customer record.");
    }
}
