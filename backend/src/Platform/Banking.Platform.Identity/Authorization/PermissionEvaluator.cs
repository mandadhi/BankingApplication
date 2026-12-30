using Banking.BuildingBlocks.Application.Security;

namespace Banking.Platform.Identity.Authorization;

/// <summary>
/// Aggregates the role → permission grants every module contributes. Built once at startup; a role with no grant
/// for a permission is denied (least privilege, no wildcard roles).
/// </summary>
public sealed class PermissionEvaluator : IPermissionEvaluator
{
    private readonly Dictionary<string, HashSet<string>> _permissionsByRole = new(StringComparer.Ordinal);

    public PermissionEvaluator(IEnumerable<IModulePermissionProvider> providers)
    {
        foreach (var grant in providers.SelectMany(p => p.GetGrants()))
        {
            if (!_permissionsByRole.TryGetValue(grant.Role, out var permissions))
            {
                permissions = new HashSet<string>(StringComparer.Ordinal);
                _permissionsByRole[grant.Role] = permissions;
            }

            permissions.Add(grant.Permission);
        }
    }

    public bool HasPermission(IEnumerable<string> roles, string permission) =>
        roles.Any(role => _permissionsByRole.TryGetValue(role, out var granted) && granted.Contains(permission));

    public IReadOnlySet<string> GetPermissions(IEnumerable<string> roles) =>
        roles.Where(_permissionsByRole.ContainsKey)
            .SelectMany(role => _permissionsByRole[role])
            .ToHashSet(StringComparer.Ordinal);
}
