using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.CustomerManagement.Domain.Customers;

public sealed record PostalAddress(string AddressLine, string City, string PostalCode, string Country)
{
    internal PostalAddress Normalize() => new(
        Guard.NotNullOrWhiteSpace(AddressLine, CustomerErrors.InvalidDetails, "Address is required.").Trim(),
        Guard.NotNullOrWhiteSpace(City, CustomerErrors.InvalidDetails, "City is required.").Trim(),
        Guard.NotNullOrWhiteSpace(PostalCode, CustomerErrors.InvalidDetails, "Postal code is required.").Trim(),
        Guard.NotNullOrWhiteSpace(Country, CustomerErrors.InvalidDetails, "Country is required.").Trim());
}

/// <summary>A mailing address and the period it applied. A change ends the row and adds a new one; rows are never deleted.</summary>
public sealed class CustomerAddress : Entity<Guid>
{
    private CustomerAddress()
    {
    }

    internal CustomerAddress(Guid customerId, PostalAddress address, DateTimeOffset nowUtc)
        : base(Guid.CreateVersion7())
    {
        CustomerId = customerId;
        AddressLine = address.AddressLine;
        City = address.City;
        PostalCode = address.PostalCode;
        Country = address.Country;
        ValidFromUtc = nowUtc;
    }

    public Guid CustomerId { get; private set; }

    public string AddressLine { get; private set; } = string.Empty;

    public string City { get; private set; } = string.Empty;

    public string PostalCode { get; private set; } = string.Empty;

    public string Country { get; private set; } = string.Empty;

    public DateTimeOffset ValidFromUtc { get; private set; }

    public DateTimeOffset? ValidToUtc { get; private set; }

    public PostalAddress ToPostalAddress() => new(AddressLine, City, PostalCode, Country);

    internal void End(DateTimeOffset nowUtc) => ValidToUtc = nowUtc;
}
