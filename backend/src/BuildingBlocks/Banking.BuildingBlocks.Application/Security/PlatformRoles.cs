namespace Banking.BuildingBlocks.Application.Security;

/// <summary>
/// Platform-wide roles issued by the identity provider. Modules map their own permissions onto these roles
/// (see <see cref="IModulePermissionProvider"/>); roles never grant data scope by themselves.
/// </summary>
public static class PlatformRoles
{
    public const string BankAdmin = "BankAdmin";
    public const string BranchManager = "BranchManager";
    public const string Teller = "Teller";
    public const string Auditor = "Auditor";
    public const string Customer = "Customer";

    public static readonly IReadOnlyList<string> All = [BankAdmin, BranchManager, Teller, Auditor, Customer];

    /// <summary>Roles whose data scope is the whole bank rather than branches or a single customer.</summary>
    public static readonly IReadOnlySet<string> GlobalScope = new HashSet<string>(StringComparer.Ordinal) { BankAdmin, Auditor };
}
