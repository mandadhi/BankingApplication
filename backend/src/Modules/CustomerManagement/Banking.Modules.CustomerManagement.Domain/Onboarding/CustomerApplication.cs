using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.CustomerManagement.Domain.Customers;

/// <summary>Persisted values; never renumber.</summary>
public enum ApplicationStatus
{
    Submitted = 1,
    UnderReview = 2,
    InformationRequested = 3,
    Approved = 4,
    Rejected = 5,
    Withdrawn = 6,
}

public enum ApplicationChannel
{
    Online = 1,
    Branch = 2,
}

/// <summary>
/// A request to become a customer of the bank, reviewed by a branch.
/// Submitted → UnderReview → Approved, Rejected or InformationRequested → Submitted. It can be withdrawn until it is decided.
/// </summary>
public sealed class CustomerApplication : AggregateRoot<Guid>
{
    public const int MaxNoteLength = 500;

    private readonly List<CustomerApplicationEvent> _history = [];

    private CustomerApplication()
    {
    }

    private CustomerApplication(Guid id)
        : base(id)
    {
    }

    public Guid CustomerId { get; private set; }

    public string BranchCode { get; private set; } = string.Empty;

    public ApplicationChannel Channel { get; private set; }

    public ApplicationStatus Status { get; private set; }

    public string SubmittedBy { get; private set; } = string.Empty;

    public DateTimeOffset SubmittedAtUtc { get; private set; }

    /// <summary>Who started the current or last review.</summary>
    public string? ReviewedBy { get; private set; }

    public DateTimeOffset? DecidedAtUtc { get; private set; }

    /// <summary>What the applicant has to supply, or why the application was rejected.</summary>
    public string? Note { get; private set; }

    public IReadOnlyCollection<CustomerApplicationEvent> History => _history.AsReadOnly();

    public bool IsOpen => Status is ApplicationStatus.Submitted or ApplicationStatus.UnderReview or ApplicationStatus.InformationRequested;

    public static CustomerApplication Submit(Guid customerId, string branchCode, ApplicationChannel channel, string actor, DateTimeOffset nowUtc)
    {
        Guard.Utc(nowUtc, nameof(nowUtc));
        var application = new CustomerApplication(Guid.CreateVersion7())
        {
            CustomerId = customerId,
            BranchCode = branchCode,
            Channel = channel,
            Status = ApplicationStatus.Submitted,
            SubmittedBy = actor,
            SubmittedAtUtc = nowUtc,
        };
        application._history.Add(new CustomerApplicationEvent(application.Id, null, ApplicationStatus.Submitted, null, actor, nowUtc));
        return application;
    }

    public void StartReview(string reviewer, DateTimeOffset nowUtc)
    {
        EnsureReviewer(reviewer);
        Move(ApplicationStatus.UnderReview, null, reviewer, nowUtc);
        ReviewedBy = reviewer;
    }

    public void RequestInformation(string note, string reviewer, DateTimeOffset nowUtc)
    {
        EnsureReviewer(reviewer);
        Move(ApplicationStatus.InformationRequested, RequireNote(note), reviewer, nowUtc);
    }

    /// <summary>The applicant supplied what was asked for.</summary>
    public void Resubmit(string? note, string actor, DateTimeOffset nowUtc) => Move(ApplicationStatus.Submitted, note, actor, nowUtc);

    public void Approve(string reviewer, KycStatus kycStatus, DateTimeOffset nowUtc)
    {
        EnsureReviewer(reviewer);
        EnsureCanMove(ApplicationStatus.Approved);
        if (kycStatus != KycStatus.Verified)
        {
            throw new DomainException(CustomerErrors.KycNotVerified, "Verify the customer's identity and address documents before approving.");
        }

        Move(ApplicationStatus.Approved, null, reviewer, nowUtc);
        DecidedAtUtc = nowUtc;
    }

    public void Reject(string reason, string reviewer, DateTimeOffset nowUtc)
    {
        EnsureReviewer(reviewer);
        Move(ApplicationStatus.Rejected, RequireNote(reason), reviewer, nowUtc);
        DecidedAtUtc = nowUtc;
    }

    public void Withdraw(string actor, DateTimeOffset nowUtc)
    {
        Move(ApplicationStatus.Withdrawn, null, actor, nowUtc);
        DecidedAtUtc = nowUtc;
    }

    private static string RequireNote(string note) =>
        Guard.NotNullOrWhiteSpace(note, CustomerErrors.InvalidDetails, "Explain this to the applicant.").Trim();

    private void EnsureReviewer(string reviewer)
    {
        if (string.Equals(reviewer, SubmittedBy, StringComparison.Ordinal))
        {
            throw new DomainException(CustomerErrors.MakerChecker, "Someone other than the person who submitted the application has to review it.");
        }
    }

    private void EnsureCanMove(ApplicationStatus target)
    {
        var allowed = target switch
        {
            ApplicationStatus.UnderReview => Status == ApplicationStatus.Submitted,
            ApplicationStatus.InformationRequested or ApplicationStatus.Approved or ApplicationStatus.Rejected => Status == ApplicationStatus.UnderReview,
            ApplicationStatus.Submitted => Status == ApplicationStatus.InformationRequested,
            ApplicationStatus.Withdrawn => IsOpen,
            _ => false,
        };
        if (!allowed)
        {
            throw new DomainException(CustomerErrors.InvalidApplicationTransition, $"An application cannot go from {Status} to {target}.");
        }
    }

    private void Move(ApplicationStatus target, string? note, string actor, DateTimeOffset nowUtc)
    {
        Guard.Utc(nowUtc, nameof(nowUtc));
        EnsureCanMove(target);
        _history.Add(new CustomerApplicationEvent(Id, Status, target, note, actor, nowUtc));
        Status = target;
        Note = note;
    }
}

/// <summary>One step of an application. Append-only.</summary>
public sealed class CustomerApplicationEvent : Entity<Guid>
{
    private CustomerApplicationEvent()
    {
    }

    internal CustomerApplicationEvent(Guid applicationId, ApplicationStatus? from, ApplicationStatus to, string? note, string actor, DateTimeOffset nowUtc)
        : base(Guid.CreateVersion7())
    {
        ApplicationId = applicationId;
        FromStatus = from;
        ToStatus = to;
        Note = note;
        Actor = actor;
        OccurredAtUtc = nowUtc;
    }

    public Guid ApplicationId { get; private set; }

    public ApplicationStatus? FromStatus { get; private set; }

    public ApplicationStatus ToStatus { get; private set; }

    public string? Note { get; private set; }

    public string Actor { get; private set; } = string.Empty;

    public DateTimeOffset OccurredAtUtc { get; private set; }
}
