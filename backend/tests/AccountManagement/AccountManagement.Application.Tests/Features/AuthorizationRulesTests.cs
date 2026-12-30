using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Application.Authorization;
using Shouldly;

namespace AccountManagement.Application.Tests.Features;

public sealed class AuthorizationRulesTests
{
    private static readonly Guid OwnCustomer = Guid.NewGuid();

    [Fact]
    public void Scope_GlobalRole_SeesEveryAccount() =>
        AccountAccessPolicy.IsInScope(new UserAccessScope(true, null, new HashSet<string>()), Guid.NewGuid(), "BR999").ShouldBeTrue();

    [Fact]
    public void Scope_Customer_SeesOnlyOwnAccounts()
    {
        var scope = new UserAccessScope(false, OwnCustomer, new HashSet<string>());

        AccountAccessPolicy.IsInScope(scope, OwnCustomer, "BR001").ShouldBeTrue();
        AccountAccessPolicy.IsInScope(scope, Guid.NewGuid(), "BR001").ShouldBeFalse();
    }

    [Fact]
    public void Scope_BranchStaff_SeesOnlyAssignedBranches()
    {
        var scope = new UserAccessScope(false, null, new HashSet<string> { "BR001" });

        AccountAccessPolicy.IsInScope(scope, Guid.NewGuid(), "BR001").ShouldBeTrue();
        AccountAccessPolicy.IsInScope(scope, Guid.NewGuid(), "BR002").ShouldBeFalse();
    }

    [Fact]
    public void Scope_None_SeesNothing() =>
        AccountAccessPolicy.IsInScope(UserAccessScope.None, Guid.NewGuid(), "BR001").ShouldBeFalse();

    [Theory]
    [InlineData(PlatformRoles.Customer, AccountPermissions.Read, true)]
    [InlineData(PlatformRoles.Customer, AccountPermissions.Create, false)]
    [InlineData(PlatformRoles.Teller, AccountPermissions.Create, true)]
    [InlineData(PlatformRoles.Teller, AccountPermissions.Approve, true)]
    [InlineData(PlatformRoles.Auditor, AccountPermissions.Read, true)]
    [InlineData(PlatformRoles.Auditor, AccountPermissions.Create, false)]
    [InlineData(PlatformRoles.BranchManager, AccountPermissions.Approve, true)]
    [InlineData(PlatformRoles.BankAdmin, AccountPermissions.Close, true)]
    public void Grants_FollowAuthorizationMatrix(string role, string permission, bool granted) =>
        new AccountManagementPermissionProvider().GetGrants().Any(g => g.Role == role && g.Permission == permission).ShouldBe(granted);
}
