using Banking.BuildingBlocks.Domain;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Domain.Customers;
using FluentValidation;

namespace Banking.Modules.CustomerManagement.Application.Features.Customers;

/// <summary>The personal details every registration and update carries, whoever fills them in.</summary>
public interface ICustomerDetails
{
    string FirstName { get; }

    string LastName { get; }

    string Email { get; }

    string Phone { get; }

    DateOnly DateOfBirth { get; }

    string AddressLine { get; }

    string City { get; }

    string PostalCode { get; }

    string Country { get; }

    string? NationalId { get; }

    string Occupation { get; }
}

internal static class CustomerDetails
{
    public static PersonalDetails ToDomain(this ICustomerDetails c) =>
        new(c.FirstName, c.LastName, c.Email, c.Phone, c.DateOfBirth, c.AddressLine, c.City, c.PostalCode, c.Country, c.Occupation);

    /// <summary>Hashes the identity number, if one was given, and makes sure no other customer has it.</summary>
    public static async Task<NationalIdentity?> ProtectIdentityAsync(
        this ICustomerDetails details, Guid customerId, INationalIdProtector protector, ICustomerRepository customers, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(details.NationalId))
        {
            return null;
        }

        var identity = protector.Protect(details.NationalId);
        return await customers.NationalIdInUseAsync(identity.Hash, customerId, cancellationToken)
            ? throw new DomainException(CustomerErrors.NationalIdInUse, "This identity number is already registered to another customer.")
            : identity;
    }

    public static NationalIdentity Require(this NationalIdentity? identity) =>
        identity ?? throw new DomainException(CustomerErrors.NationalIdRequired, "An identity number is required to register.");
}

internal abstract class CustomerDetailsValidator<T> : AbstractValidator<T>
    where T : ICustomerDetails
{
    protected CustomerDetailsValidator()
    {
        RuleFor(c => c.FirstName).NotEmpty().MaximumLength(100);
        RuleFor(c => c.LastName).NotEmpty().MaximumLength(100);
        RuleFor(c => c.Email).NotEmpty().EmailAddress().MaximumLength(254);
        RuleFor(c => c.Phone).NotEmpty().Matches(@"^\+?[0-9 ()-]{7,20}$").WithMessage("Phone number is not valid.");
        RuleFor(c => c.DateOfBirth).NotEmpty();
        RuleFor(c => c.AddressLine).NotEmpty().MaximumLength(200);
        RuleFor(c => c.City).NotEmpty().MaximumLength(100);
        RuleFor(c => c.PostalCode).NotEmpty().MaximumLength(20);
        RuleFor(c => c.Country).NotEmpty().MaximumLength(100);
        RuleFor(c => c.Occupation).NotEmpty().MaximumLength(100);
        RuleFor(c => c.NationalId).Matches("^(?=(-*[A-Za-z0-9]){4})[A-Za-z0-9-]{6,20}$").When(c => !string.IsNullOrWhiteSpace(c.NationalId))
            .WithMessage("Identity number must be 6-20 letters, digits or dashes, with at least four letters or digits.");
    }
}

internal static class BranchCodeRule
{
    public static IRuleBuilderOptions<T, string> BranchCode<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().Matches("^[A-Za-z0-9]{3,10}$").WithMessage("Branch code must be 3-10 letters or digits.");
}
