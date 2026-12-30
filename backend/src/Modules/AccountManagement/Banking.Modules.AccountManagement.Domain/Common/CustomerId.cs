namespace Banking.Modules.AccountManagement.Domain.Common;

/// <summary>
/// Stable identifier of a customer owned by the (future) Customer Management module. Account Management stores
/// only this reference; customer data is obtained through an explicit contract, never by reading customer tables.
/// </summary>
public readonly record struct CustomerId(Guid Value)
{
    public static CustomerId From(Guid value) =>
        value == Guid.Empty ? throw new Banking.BuildingBlocks.Domain.DomainException("customer.invalid_id", "Customer id is required.") : new CustomerId(value);

    public override string ToString() => Value.ToString();
}
