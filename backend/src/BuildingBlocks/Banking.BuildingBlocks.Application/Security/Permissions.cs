namespace Banking.BuildingBlocks.Application.Security;

/// <summary>
/// Declares the permission a MediatR request requires. Every request in a module application assembly must carry
/// this attribute (enforced by architecture tests and at runtime by the authorization behaviour): fail closed.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class RequiresPermissionAttribute(string permission) : Attribute
{
    public string Permission { get; } = permission;
}

/// <summary>A role is granted a permission. Contributed by modules through <see cref="IModulePermissionProvider"/>.</summary>
public sealed record PermissionGrant(string Role, string Permission);

/// <summary>Each module declares which platform roles receive which of its permissions.</summary>
public interface IModulePermissionProvider
{
    IEnumerable<PermissionGrant> GetGrants();
}

/// <summary>Evaluates role-based permissions aggregated from all modules.</summary>
public interface IPermissionEvaluator
{
    bool HasPermission(IEnumerable<string> roles, string permission);
}
