using Banking.BuildingBlocks.Application.Security;
using Banking.Platform.Identity.Authorization;
using Shouldly;

namespace Platform.Tests;

public sealed class IdentityTests
{
    private sealed class FakeModule(params PermissionGrant[] grants) : IModulePermissionProvider
    {
        public IEnumerable<PermissionGrant> GetGrants() => grants;
    }

    [Fact]
    public void PermissionEvaluator_AggregatesGrantsFromAllModules()
    {
        var evaluator = new PermissionEvaluator([
            new FakeModule(new PermissionGrant(PlatformRoles.Teller, "accounts.read")),
            new FakeModule(new PermissionGrant(PlatformRoles.Teller, "payments.read")),
        ]);

        evaluator.HasPermission([PlatformRoles.Teller], "accounts.read").ShouldBeTrue();
        evaluator.HasPermission([PlatformRoles.Teller], "payments.read").ShouldBeTrue();
        evaluator.GetPermissions([PlatformRoles.Teller]).Count.ShouldBe(2);
    }

    [Fact]
    public void PermissionEvaluator_UngrantedRoleOrUnknownRole_IsDenied()
    {
        var evaluator = new PermissionEvaluator([new FakeModule(new PermissionGrant(PlatformRoles.Teller, "accounts.read"))]);

        evaluator.HasPermission([PlatformRoles.Customer], "accounts.read").ShouldBeFalse();
        evaluator.HasPermission(["root"], "accounts.read").ShouldBeFalse();
        evaluator.HasPermission([], "accounts.read").ShouldBeFalse();
    }

    [Fact]
    public void UserAccessScope_BranchAccess_RespectsGlobalAndAssignedBranches()
    {
        new UserAccessScope(true, null, new HashSet<string>()).CanAccessBranch("BR777").ShouldBeTrue();
        new UserAccessScope(false, null, new HashSet<string> { "BR001" }).CanAccessBranch("BR002").ShouldBeFalse();
        UserAccessScope.None.CanAccessBranch("BR001").ShouldBeFalse();
    }
}
