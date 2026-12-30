using Banking.BuildingBlocks.Application.Security;

namespace Banking.Modules.FundTransfer.Application.Authorization;

/// <summary>Permissions owned by Fund Transfer.</summary>
public static class TransferPermissions
{
    /// <summary>A customer sends money from their own accounts.</summary>
    public const string Initiate = "transfers.initiate";

    /// <summary>Read transfers and statements within the caller's data scope.</summary>
    public const string Read = "transfers.read";

    /// <summary>
    /// Employees who list transfers without naming an account: auditors only. Other staff see an account's transfers
    /// after opening it, and the queue of transfers waiting for review. Customers always see their own.
    /// </summary>
    public const string Browse = "transfers.browse";

    /// <summary>Approve or reject high-value transfers of the employee's branch.</summary>
    public const string Review = "transfers.review";

    /// <summary>Post cash deposits and withdrawals at the counter.</summary>
    public const string PostCash = "cash.post";
}

internal sealed class FundTransferPermissionProvider : IModulePermissionProvider
{
    public IEnumerable<PermissionGrant> GetGrants()
    {
        yield return new(PlatformRoles.Customer, TransferPermissions.Initiate);
        yield return new(PlatformRoles.Auditor, TransferPermissions.Browse);
        foreach (var role in PlatformRoles.All)
        {
            yield return new(role, TransferPermissions.Read);
        }

        foreach (var role in new[] { PlatformRoles.BankAdmin, PlatformRoles.BranchManager, PlatformRoles.Teller })
        {
            yield return new(role, TransferPermissions.Review);
        }

        foreach (var role in new[] { PlatformRoles.BranchManager, PlatformRoles.Teller })
        {
            yield return new(role, TransferPermissions.PostCash);
        }
    }
}
