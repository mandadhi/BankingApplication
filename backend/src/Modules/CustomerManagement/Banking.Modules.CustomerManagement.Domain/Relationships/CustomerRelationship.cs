using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.CustomerManagement.Domain.Customers;

public enum HolderRole
{
    Primary = 1,
    Secondary = 2,
}

/// <summary>
/// A secondary (joint) holder of an account. The primary holder is the account's customer in Account Management and is
/// not repeated here. Ending a relationship keeps the row, so the rows are also the history.
/// </summary>
public sealed class CustomerRelationship : AggregateRoot<Guid>
{
    public const int MaxReasonLength = 500;

    private CustomerRelationship()
    {
    }

    private CustomerRelationship(Guid id)
        : base(id)
    {
    }

    public Guid CustomerId { get; private set; }

    /// <summary>Account in Account Management (no foreign key across modules).</summary>
    public Guid AccountId { get; private set; }

    public string StartedBy { get; private set; } = string.Empty;

    public DateTimeOffset StartedAtUtc { get; private set; }

    public string? EndedBy { get; private set; }

    public DateTimeOffset? EndedAtUtc { get; private set; }

    public string? EndReason { get; private set; }

    public static CustomerRelationship AddJointHolder(Customer holder, Guid accountId, Guid primaryCustomerId, string actor, DateTimeOffset nowUtc)
    {
        Guard.Utc(nowUtc, nameof(nowUtc));
        if (holder.Id == primaryCustomerId)
        {
            throw new DomainException(CustomerErrors.InvalidHolder, "This customer is already the primary holder of the account.");
        }

        if (!holder.IsEligibleForProducts(requireOnboarding: true, DateOnly.FromDateTime(nowUtc.UtcDateTime)))
        {
            throw new DomainException(CustomerErrors.InvalidHolder, "A joint holder must be an active customer with a valid identity verification.");
        }

        return new CustomerRelationship(Guid.CreateVersion7())
        {
            CustomerId = holder.Id,
            AccountId = accountId,
            StartedBy = actor,
            StartedAtUtc = nowUtc,
        };
    }

    public void End(string reason, string actor, DateTimeOffset nowUtc)
    {
        Guard.Utc(nowUtc, nameof(nowUtc));
        if (EndedAtUtc is not null)
        {
            throw new DomainException(CustomerErrors.RelationshipEnded, "This relationship has already ended.");
        }

        EndReason = Guard.NotNullOrWhiteSpace(reason, CustomerErrors.InvalidDetails, "A reason is required.").Trim();
        EndedBy = actor;
        EndedAtUtc = nowUtc;
    }
}
