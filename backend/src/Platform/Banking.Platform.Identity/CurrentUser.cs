using System.Security.Claims;
using Banking.BuildingBlocks.Application.Security;
using Banking.Platform.Identity.Authorization;
using Banking.Platform.Identity.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Banking.Platform.Identity;

/// <summary>
/// Request-scoped view of the authenticated caller. Roles come from the validated token; data scope comes from the
/// bank-owned access profile. A missing or inactive profile yields no scope (deny by default).
/// </summary>
public sealed class CurrentUser(
    IHttpContextAccessor accessor,
    PermissionEvaluator permissions,
    IdentityAccessDbContext identityStore,
    IOptions<PlatformAuthenticationOptions> options) : ICurrentUser
{
    private static readonly HashSet<string> BranchScopedRoles = new(StringComparer.Ordinal) { PlatformRoles.BranchManager, PlatformRoles.Teller };
    private UserAccessScope? _scope;
    private IReadOnlySet<string>? _roles;

    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public string? SubjectId => IsAuthenticated ? Principal!.FindFirst("sub")?.Value : null;

    public IReadOnlySet<string> Roles => _roles ??= IsAuthenticated
        ? Principal!.FindAll(options.Value.RoleClaimType).Select(c => c.Value).Where(PlatformRoles.All.Contains).ToHashSet(StringComparer.Ordinal)
        : new HashSet<string>();

    public bool HasPermission(string permission) => IsAuthenticated && permissions.HasPermission(Roles, permission);

    public IReadOnlySet<string> GetPermissions() => permissions.GetPermissions(Roles);

    public async Task<UserAccessScope> GetAccessScopeAsync(CancellationToken cancellationToken)
    {
        if (_scope is not null)
        {
            return _scope;
        }

        if (SubjectId is null)
        {
            return _scope = UserAccessScope.None;
        }

        var profile = await identityStore.UserAccessProfiles
            .AsNoTracking()
            .Include(p => p.BranchAssignments)
            .SingleOrDefaultAsync(p => p.SubjectId == SubjectId, cancellationToken);

        if (profile is not { IsActive: true })
        {
            return _scope = UserAccessScope.None;
        }

        var isGlobal = Roles.Overlaps(PlatformRoles.GlobalScope);
        var customerId = Roles.Contains(PlatformRoles.Customer) ? profile.CustomerId : null;
        var branches = Roles.Overlaps(BranchScopedRoles)
            ? profile.BranchAssignments.Select(a => a.BranchCode).ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);

        return _scope = new UserAccessScope(isGlobal, customerId, branches);
    }
}
