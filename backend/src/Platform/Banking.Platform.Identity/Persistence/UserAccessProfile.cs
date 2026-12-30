namespace Banking.Platform.Identity.Persistence;

/// <summary>
/// Maps an identity-provider subject to the data the bank allows it to reach. The identity provider proves *who*
/// the caller is; this bank-owned record decides *which* customer or branches that person is linked to. Scope is
/// therefore never taken from token claims a client could influence or from request bodies.
/// </summary>
public sealed class UserAccessProfile
{
    private readonly List<UserBranchAssignment> _branchAssignments = [];

    private UserAccessProfile()
    {
    }

    public Guid Id { get; private set; }

    public string SubjectId { get; private set; } = string.Empty;

    /// <summary>Set only for customer users: the customer whose accounts they may access.</summary>
    public Guid? CustomerId { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? UpdatedAtUtc { get; private set; }

    public IReadOnlyCollection<UserBranchAssignment> BranchAssignments => _branchAssignments.AsReadOnly();

    public static UserAccessProfile Create(string subjectId, Guid? customerId, IEnumerable<string> branchCodes, DateTimeOffset nowUtc)
    {
        var profile = new UserAccessProfile
        {
            Id = Guid.NewGuid(),
            SubjectId = subjectId,
            CustomerId = customerId,
            IsActive = true,
            CreatedAtUtc = nowUtc,
        };
        profile._branchAssignments.AddRange(branchCodes.Distinct(StringComparer.Ordinal).Select(code => new UserBranchAssignment(profile.Id, code)));
        return profile;
    }
}

public sealed class UserBranchAssignment(Guid profileId, string branchCode)
{
    public Guid ProfileId { get; private set; } = profileId;

    public string BranchCode { get; private set; } = branchCode;
}
