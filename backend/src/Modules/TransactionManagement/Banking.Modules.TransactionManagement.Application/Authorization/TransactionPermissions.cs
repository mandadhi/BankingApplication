using Banking.BuildingBlocks.Application.Security;

namespace Banking.Modules.TransactionManagement.Application.Authorization;

/// <summary>Permissions owned by Transaction Management. Every one is combined with the caller's data scope.</summary>
public static class TransactionPermissions
{
    /// <summary>Read transactions and summaries within the caller's data scope.</summary>
    public const string Read = "transactions.read";

    /// <summary>
    /// List and total transactions without naming a customer or account: customers (their own) and auditors. Other
    /// staff see a customer's transactions after opening that customer, so nothing is loaded that nobody asked for.
    /// </summary>
    public const string Browse = "transactions.browse";

    /// <summary>Post deposits and withdrawals for accounts of the employee's branch.</summary>
    public const string PostCash = "transactions.cash.post";

    /// <summary>A customer moves money between their own accounts.</summary>
    public const string Transfer = "transactions.transfer";

    /// <summary>Reverse a completed transaction of the employee's branch.</summary>
    public const string Reverse = "transactions.reverse";

    /// <summary>See the double-entry ledger lines behind a transaction, including the bank's internal accounts.</summary>
    public const string ReadLedger = "transactions.ledger.read";

    /// <summary>See who did what to a transaction.</summary>
    public const string ReadAudit = "transactions.audit.read";

    public const string ReadLimits = "transactions.limits.read";

    public const string ManageLimits = "transactions.limits.manage";
}

internal sealed class TransactionPermissionProvider : IModulePermissionProvider
{
    private static readonly Dictionary<string, string[]> Grants = new(StringComparer.Ordinal)
    {
        [TransactionPermissions.Read] = [.. PlatformRoles.All],
        [TransactionPermissions.Browse] = [PlatformRoles.Customer, PlatformRoles.Auditor],
        [TransactionPermissions.ReadLimits] = [.. PlatformRoles.All],
        [TransactionPermissions.PostCash] = [PlatformRoles.BranchManager, PlatformRoles.Teller],
        [TransactionPermissions.Transfer] = [PlatformRoles.Customer],
        [TransactionPermissions.Reverse] = [PlatformRoles.BranchManager],
        [TransactionPermissions.ReadLedger] = [PlatformRoles.BankAdmin, PlatformRoles.BranchManager, PlatformRoles.Teller, PlatformRoles.Auditor],
        [TransactionPermissions.ReadAudit] = [PlatformRoles.BankAdmin, PlatformRoles.BranchManager, PlatformRoles.Auditor],
        [TransactionPermissions.ManageLimits] = [PlatformRoles.BankAdmin],
    };

    public IEnumerable<PermissionGrant> GetGrants() =>
        Grants.SelectMany(g => g.Value.Select(role => new PermissionGrant(role, g.Key)));
}
