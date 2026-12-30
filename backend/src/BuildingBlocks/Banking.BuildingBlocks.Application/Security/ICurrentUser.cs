namespace Banking.BuildingBlocks.Application.Security;

/// <summary>
/// The authenticated caller, as established by the platform from the validated access token and the bank's own
/// access-profile store. Application code must use this, never identifiers supplied in a request body.
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    /// <summary>The identity provider's stable subject identifier (<c>sub</c> claim).</summary>
    string? SubjectId { get; }

    IReadOnlySet<string> Roles { get; }

    bool HasPermission(string permission);

    /// <summary>Resolves which data the caller may see. Loaded once per request from the identity schema.</summary>
    Task<UserAccessScope> GetAccessScopeAsync(CancellationToken cancellationToken);
}

/// <summary>Data-level scope of a caller.</summary>
/// <param name="IsGlobal">True for bank-wide roles (administrators, auditors).</param>
/// <param name="CustomerId">Set when the caller is a customer: they may only see their own accounts.</param>
/// <param name="BranchCodes">Branches a staff member is assigned to.</param>
public sealed record UserAccessScope(bool IsGlobal, Guid? CustomerId, IReadOnlySet<string> BranchCodes)
{
    public static readonly UserAccessScope None = new(false, null, new HashSet<string>());

    public bool CanAccessBranch(string branchCode) => IsGlobal || BranchCodes.Contains(branchCode);
}
