namespace Banking.Modules.AccountManagement.Domain.Accounts;

/// <summary>Internal surrogate identifier of a bank account. Distinct from the customer-facing account number.</summary>
public readonly record struct AccountId(Guid Value)
{
    public static AccountId New() => new(Guid.CreateVersion7());

    public override string ToString() => Value.ToString();
}
