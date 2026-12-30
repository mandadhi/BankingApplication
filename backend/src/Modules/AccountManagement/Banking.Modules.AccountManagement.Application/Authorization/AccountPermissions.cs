using Banking.BuildingBlocks.Application.Security;

namespace Banking.Modules.AccountManagement.Application.Authorization;

/// <summary>Permissions owned by Account Management. Keep in sync with docs/06-security/authorization-matrix.md.</summary>
public static class AccountPermissions
{
    public const string Read = "accounts.read";

    /// <summary>Staff browsing of other people's accounts within their scope (drives the staff UI).</summary>
    public const string ReadAny = "accounts.read.any";

    /// <summary>A customer applying for an account for themselves.</summary>
    public const string Apply = "accounts.apply";
    public const string ReadBalance = "accounts.balance.read";
    public const string Create = "accounts.create";
    public const string Approve = "accounts.approve";
    public const string Freeze = "accounts.freeze";

    /// <summary>Decide on customers' requests to close an account.</summary>
    public const string Close = "accounts.close";

    /// <summary>A customer asking to close their own account.</summary>
    public const string RequestClosure = "accounts.closure.request";
}

/// <summary>Role → permission grants for this module. Data scope (own customer / assigned branches) is applied separately.</summary>
internal sealed class AccountManagementPermissionProvider : IModulePermissionProvider
{
    public IEnumerable<PermissionGrant> GetGrants()
    {
        string[] staffRead = [PlatformRoles.BankAdmin, PlatformRoles.BranchManager, PlatformRoles.Teller, PlatformRoles.Auditor, PlatformRoles.Customer];
        foreach (var role in staffRead)
        {
            yield return new(role, AccountPermissions.Read);
            yield return new(role, AccountPermissions.ReadBalance);
        }

        foreach (var role in new[] { PlatformRoles.BankAdmin, PlatformRoles.BranchManager, PlatformRoles.Teller, PlatformRoles.Auditor })
        {
            yield return new(role, AccountPermissions.ReadAny);
        }

        yield return new(PlatformRoles.Customer, AccountPermissions.Apply);
        yield return new(PlatformRoles.Customer, AccountPermissions.RequestClosure);

        // Bank employees (tellers) review and approve applications; maker-checker still applies in the domain.
        foreach (var role in new[] { PlatformRoles.BankAdmin, PlatformRoles.BranchManager, PlatformRoles.Teller })
        {
            yield return new(role, AccountPermissions.Create);
            yield return new(role, AccountPermissions.Approve);
        }

        foreach (var role in new[] { PlatformRoles.BankAdmin, PlatformRoles.BranchManager })
        {
            yield return new(role, AccountPermissions.Freeze);
            yield return new(role, AccountPermissions.Close);
        }
    }
}
