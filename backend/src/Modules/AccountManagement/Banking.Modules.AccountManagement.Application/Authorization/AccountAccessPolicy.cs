using Banking.BuildingBlocks.Application.Security;

namespace Banking.Modules.AccountManagement.Application.Authorization;

/// <summary>
/// Resource-level rule: global roles see every account, staff see accounts of their assigned branches, customers
/// see only their own accounts. Applied after the permission check in the pipeline.
/// </summary>
internal sealed class AccountAccessPolicy(ICurrentUser currentUser)
{
    public Task<UserAccessScope> GetScopeAsync(CancellationToken cancellationToken) => currentUser.GetAccessScopeAsync(cancellationToken);

    public async Task<bool> CanAccessAsync(Guid customerId, string branchCode, CancellationToken cancellationToken)
    {
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        return IsInScope(scope, customerId, branchCode);
    }

    /// <summary>Staff actions (approve, freeze): global roles or staff assigned to the account's branch. Never the owner.</summary>
    public async Task<bool> CanAccessStaffAsync(string branchCode, CancellationToken cancellationToken)
    {
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        return scope.IsGlobal || scope.BranchCodes.Contains(branchCode);
    }

    internal static bool IsInScope(UserAccessScope scope, Guid customerId, string branchCode) =>
        scope.IsGlobal
        || (scope.CustomerId is { } ownCustomer && ownCustomer == customerId)
        || scope.BranchCodes.Contains(branchCode);
}
