using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.Operations.Domain.Workforce;

/// <summary>A branch of the bank (reference data).</summary>
public sealed class Branch : Entity<string>
{
    private Branch()
    {
    }

    public Branch(string code, string name, string city)
        : base(code)
    {
        Name = name;
        City = city;
    }

    public string Name { get; private set; } = string.Empty;

    public string City { get; private set; } = string.Empty;
}

/// <summary>
/// A member of staff, keyed by their identity-provider subject id. Comes from the HR system in production;
/// seeded in Development.
/// </summary>
public sealed class Employee : Entity<string>
{
    private Employee()
    {
    }

    public Employee(string subjectId, string fullName, string email, string role, string jobTitle, string? branchCode, string? managerSubjectId)
        : base(Guard.NotNullOrWhiteSpace(subjectId, "employee.invalid_subject", "Subject id is required."))
    {
        FullName = fullName;
        Email = email;
        Role = role;
        JobTitle = jobTitle;
        BranchCode = branchCode;
        ManagerSubjectId = managerSubjectId;
        IsActive = true;
    }

    public string FullName { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    /// <summary>Platform role (Teller, BranchManager, BankAdmin, Auditor).</summary>
    public string Role { get; private set; } = string.Empty;

    public string JobTitle { get; private set; } = string.Empty;

    /// <summary>Null for head-office staff.</summary>
    public string? BranchCode { get; private set; }

    public string? ManagerSubjectId { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>Last time the employee picked up, worked on or finished a task.</summary>
    public DateTimeOffset? LastActivityAtUtc { get; private set; }

    public void RecordActivity(DateTimeOffset nowUtc) => LastActivityAtUtc = nowUtc;
}

/// <summary>Monthly goals for a branch, set by the bank administrator.</summary>
public sealed class BranchTarget
{
    private BranchTarget()
    {
    }

    public BranchTarget(string branchCode, string month, int newAccountsTarget, int transactionsTarget, string updatedBy, DateTimeOffset nowUtc)
    {
        BranchCode = branchCode;
        Month = month;
        Set(newAccountsTarget, transactionsTarget, updatedBy, nowUtc);
    }

    public string BranchCode { get; private set; } = string.Empty;

    /// <summary>yyyy-MM.</summary>
    public string Month { get; private set; } = string.Empty;

    public int NewAccountsTarget { get; private set; }

    public int TransactionsTarget { get; private set; }

    public string UpdatedBy { get; private set; } = string.Empty;

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public void Set(int newAccountsTarget, int transactionsTarget, string updatedBy, DateTimeOffset nowUtc)
    {
        if (newAccountsTarget is < 0 or > 100_000 || transactionsTarget is < 0 or > 10_000_000)
        {
            throw new DomainException(OperationsErrors.InvalidTarget, "Targets must be zero or positive.");
        }

        NewAccountsTarget = newAccountsTarget;
        TransactionsTarget = transactionsTarget;
        UpdatedBy = updatedBy;
        UpdatedAtUtc = nowUtc;
    }
}
