using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.AccountManagement.Domain.AccountTypes;

/// <summary>Product definition an account is opened under (reference data owned by this module).</summary>
public sealed class AccountType : Entity<string>
{
    private AccountType()
    {
    }

    public AccountType(string code, string name, AccountCategory category, bool isActive)
        : base(Guard.NotNullOrWhiteSpace(code, "account_type.invalid_code", "Account type code is required.").ToUpperInvariant())
    {
        Name = Guard.NotNullOrWhiteSpace(name, "account_type.invalid_name", "Account type name is required.");
        Category = category;
        IsActive = isActive;
    }

    public string Name { get; private set; } = string.Empty;

    public AccountCategory Category { get; private set; }

    /// <summary>Inactive types remain on existing accounts but cannot be used to open new ones.</summary>
    public bool IsActive { get; private set; }
}

public enum AccountCategory
{
    Savings = 1,
    Current = 2,
    Salary = 3,
}
