namespace Banking.Modules.CustomerManagement.Domain.Auditing;

/// <summary>Persisted values; never renumber.</summary>
public enum CustomerAuditAction
{
    Registered = 1,
    ProfileUpdated = 2,
    MailingAddressChanged = 3,
    StatusChanged = 4,
    ApplicationSubmitted = 10,
    ApplicationReviewStarted = 11,
    ApplicationInformationRequested = 12,
    ApplicationResubmitted = 13,
    ApplicationApproved = 14,
    ApplicationRejected = 15,
    ApplicationWithdrawn = 16,
    DocumentUploaded = 20,
    DocumentVerified = 21,
    DocumentRejected = 22,
    DocumentOpened = 23,
    KycVerified = 30,
    KycRejected = 31,
    KycReset = 32,
    JointHolderAdded = 40,
    JointHolderRemoved = 41,
}

/// <summary>
/// Append-only record of what happened to a customer, written in the same database transaction as the change itself.
/// Details name fields, statuses and types; never the values of personal data.
/// </summary>
public sealed class CustomerAuditLog
{
    public const int MaxDetailsLength = 600;

    private CustomerAuditLog()
    {
    }

    public CustomerAuditLog(CustomerAuditAction action, Guid customerId, Guid? relatedId, string? details, string actor, string? correlationId, DateTimeOffset occurredAtUtc)
    {
        Id = Guid.CreateVersion7();
        Action = action;
        CustomerId = customerId;
        RelatedId = relatedId;
        Details = details?.Length > MaxDetailsLength ? details[..MaxDetailsLength] : details;
        Actor = actor;
        CorrelationId = correlationId;
        OccurredAtUtc = occurredAtUtc;
    }

    public Guid Id { get; private set; }

    public CustomerAuditAction Action { get; private set; }

    public Guid CustomerId { get; private set; }

    /// <summary>The application, document or account concerned.</summary>
    public Guid? RelatedId { get; private set; }

    public string? Details { get; private set; }

    public string Actor { get; private set; } = string.Empty;

    public string? CorrelationId { get; private set; }

    public DateTimeOffset OccurredAtUtc { get; private set; }
}
