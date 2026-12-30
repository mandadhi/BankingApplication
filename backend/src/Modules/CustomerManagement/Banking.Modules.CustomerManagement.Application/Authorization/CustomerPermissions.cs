using Banking.BuildingBlocks.Application.Security;

namespace Banking.Modules.CustomerManagement.Application.Authorization;

/// <summary>Permissions owned by Customer Management. Every one is combined with <see cref="CustomerAccess"/>.</summary>
public static class CustomerPermissions
{
    /// <summary>A customer reads and maintains their own profile.</summary>
    public const string Self = "customers.self";

    /// <summary>Staff look up customers.</summary>
    public const string Read = "customers.read";

    /// <summary>Open one customer's record: customers their own, staff any they may look up.</summary>
    public const string View = "customers.view";

    /// <summary>Supply a customer's onboarding data (applications, documents, addresses): one's own, or for a customer at the branch.</summary>
    public const string Contribute = "customers.contribute";

    /// <summary>Register people at a branch and complete their details until they are active customers.</summary>
    public const string Register = "customers.register";

    /// <summary>Change any customer's details and status, and the joint holders of accounts.</summary>
    public const string Manage = "customers.manage";

    /// <summary>Decide on onboarding applications.</summary>
    public const string ReviewApplications = "customers.applications.review";

    /// <summary>Open uploaded documents and decide on them.</summary>
    public const string ReviewKyc = "customers.kyc.review";

    /// <summary>See who did what to a customer.</summary>
    public const string ReadAudit = "customers.audit.read";
}

internal sealed class CustomerManagementPermissionProvider : IModulePermissionProvider
{
    private static readonly string[] Managers = [PlatformRoles.BankAdmin, PlatformRoles.BranchManager];
    private static readonly string[] Staff = [.. Managers, PlatformRoles.Teller];

    private static readonly Dictionary<string, string[]> Grants = new(StringComparer.Ordinal)
    {
        [CustomerPermissions.Self] = [PlatformRoles.Customer],
        [CustomerPermissions.Read] = [.. Staff, PlatformRoles.Auditor],
        [CustomerPermissions.View] = [.. PlatformRoles.All],
        [CustomerPermissions.Contribute] = [.. Staff, PlatformRoles.Customer],
        [CustomerPermissions.Register] = Staff,
        [CustomerPermissions.Manage] = Managers,
        [CustomerPermissions.ReviewApplications] = Managers,
        [CustomerPermissions.ReviewKyc] = Managers,
        [CustomerPermissions.ReadAudit] = [.. Managers, PlatformRoles.Auditor],
    };

    public IEnumerable<PermissionGrant> GetGrants() =>
        Grants.SelectMany(g => g.Value.Select(role => new PermissionGrant(role, g.Key)));
}
