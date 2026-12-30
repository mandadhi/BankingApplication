using Banking.BuildingBlocks.Application.Security;

namespace Banking.Modules.Operations.Application.Authorization;

/// <summary>Permissions owned by Operations.</summary>
public static class OperationsPermissions
{
    public const string ReadBranches = "branches.read";
    public const string WorkTasks = "tasks.work";
    public const string ManageTasks = "tasks.manage";
    public const string ReadEmployees = "employees.read";
    public const string ReadInsights = "insights.read";
    public const string ReadBranchInsights = "insights.branch";
    public const string ManageTargets = "targets.manage";
}

internal sealed class OperationsPermissionProvider : IModulePermissionProvider
{
    public IEnumerable<PermissionGrant> GetGrants()
    {
        foreach (var role in PlatformRoles.All)
        {
            yield return new(role, OperationsPermissions.ReadBranches);
        }

        foreach (var role in new[] { PlatformRoles.BranchManager, PlatformRoles.Teller })
        {
            yield return new(role, OperationsPermissions.WorkTasks);
        }

        foreach (var role in new[] { PlatformRoles.BankAdmin, PlatformRoles.BranchManager })
        {
            yield return new(role, OperationsPermissions.ManageTasks);
            yield return new(role, OperationsPermissions.ReadBranchInsights);
        }

        foreach (var role in new[] { PlatformRoles.BankAdmin, PlatformRoles.BranchManager, PlatformRoles.Auditor })
        {
            yield return new(role, OperationsPermissions.ReadEmployees);
        }

        foreach (var role in new[] { PlatformRoles.BankAdmin, PlatformRoles.Auditor })
        {
            yield return new(role, OperationsPermissions.ReadInsights);
        }

        yield return new(PlatformRoles.BankAdmin, OperationsPermissions.ManageTargets);
    }
}
