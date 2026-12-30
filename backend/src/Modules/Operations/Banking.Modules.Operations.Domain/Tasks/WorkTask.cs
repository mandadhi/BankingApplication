using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.Operations.Domain.Tasks;

/// <summary>
/// A unit of branch work. System tasks are opened and closed from business events (an account application, a
/// transfer awaiting review); managers create general tasks. Lifecycle: Open → Assigned → InProgress → Completed,
/// with Release (back to Open), Pause (InProgress → Assigned) and Cancel. An employee works on one task at a time.
/// </summary>
public sealed class WorkTask : AggregateRoot<Guid>
{
    public const string SystemActor = "system";
    public const int MaxTitleLength = 150;
    public const int MaxDescriptionLength = 1000;

    private WorkTask()
    {
    }

    private WorkTask(Guid id)
        : base(id)
    {
    }

    public WorkTaskType Type { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string? Description { get; private set; }

    public string BranchCode { get; private set; } = string.Empty;

    public WorkTaskPriority Priority { get; private set; }

    public WorkTaskStatus Status { get; private set; }

    /// <summary>The account or transfer the task is about (system tasks).</summary>
    public Guid? RelatedResourceId { get; private set; }

    public string? AssigneeSubjectId { get; private set; }

    public string CreatedBy { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? AssignedAtUtc { get; private set; }

    public DateTimeOffset? StartedAtUtc { get; private set; }

    public DateTimeOffset? CompletedAtUtc { get; private set; }

    public string? CompletedBy { get; private set; }

    public string? CompletionNote { get; private set; }

    public DateTimeOffset? DueAtUtc { get; private set; }

    public bool IsClosed => Status is WorkTaskStatus.Completed or WorkTaskStatus.Cancelled;

    public static WorkTask CreateSystem(WorkTaskType type, string title, string? description, string branchCode, WorkTaskPriority priority, Guid relatedResourceId, DateTimeOffset? dueAtUtc, DateTimeOffset nowUtc) =>
        Create(type, title, description, branchCode, priority, relatedResourceId, SystemActor, dueAtUtc, nowUtc);

    public static WorkTask CreateGeneral(string title, string? description, string branchCode, WorkTaskPriority priority, string createdBy, DateTimeOffset? dueAtUtc, DateTimeOffset nowUtc) =>
        Create(WorkTaskType.General, title, description, branchCode, priority, null, createdBy, dueAtUtc, nowUtc);

    /// <summary>An employee takes an open task from the branch queue.</summary>
    public void Claim(string subjectId, DateTimeOffset nowUtc)
    {
        if (Status != WorkTaskStatus.Open)
        {
            throw Invalid("claimed");
        }

        AssignTo(subjectId, nowUtc);
    }

    /// <summary>A manager gives the task to an employee (re-assigning stops any work in progress).</summary>
    public void Assign(string assigneeSubjectId, DateTimeOffset nowUtc)
    {
        if (IsClosed)
        {
            throw Invalid("assigned");
        }

        if (AssigneeSubjectId == assigneeSubjectId)
        {
            return;
        }

        StartedAtUtc = null;
        AssignTo(assigneeSubjectId, nowUtc);
    }

    /// <summary>Starts work. An open task is claimed on the way; a task assigned to someone else cannot be started.</summary>
    public void Start(string subjectId, DateTimeOffset nowUtc)
    {
        if (IsClosed)
        {
            throw Invalid("started");
        }

        if (Status == WorkTaskStatus.Open)
        {
            AssignTo(subjectId, nowUtc);
        }
        else if (AssigneeSubjectId != subjectId)
        {
            throw new DomainException(OperationsErrors.AssignedToSomeoneElse, "This task is assigned to someone else.");
        }

        if (Status != WorkTaskStatus.InProgress)
        {
            Status = WorkTaskStatus.InProgress;
            StartedAtUtc = nowUtc;
        }
    }

    /// <summary>The employee switched to another task.</summary>
    public void Pause()
    {
        if (Status == WorkTaskStatus.InProgress)
        {
            Status = WorkTaskStatus.Assigned;
            StartedAtUtc = null;
        }
    }

    /// <summary>Hands the task back to the branch queue.</summary>
    public void Release(string subjectId)
    {
        if (Status is not (WorkTaskStatus.Assigned or WorkTaskStatus.InProgress))
        {
            throw Invalid("released");
        }

        if (AssigneeSubjectId != subjectId)
        {
            throw new DomainException(OperationsErrors.AssignedToSomeoneElse, "Only the assignee can release this task.");
        }

        Status = WorkTaskStatus.Open;
        AssigneeSubjectId = null;
        AssignedAtUtc = null;
        StartedAtUtc = null;
    }

    /// <summary>Finishes the task. Whoever completes an unassigned task becomes its assignee, for the record.</summary>
    public void Complete(string completedBy, string? note, DateTimeOffset nowUtc)
    {
        if (IsClosed)
        {
            throw Invalid("completed");
        }

        Guard.NotNullOrWhiteSpace(completedBy, "task.actor_required", "The completing user is required.");
        AssigneeSubjectId ??= completedBy;
        AssignedAtUtc ??= nowUtc;
        StartedAtUtc ??= nowUtc;
        Status = WorkTaskStatus.Completed;
        CompletedAtUtc = nowUtc;
        CompletedBy = completedBy;
        CompletionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim()[..Math.Min(note.Trim().Length, 500)];
    }

    public void Cancel(string reason, DateTimeOffset nowUtc)
    {
        if (IsClosed)
        {
            return;
        }

        Status = WorkTaskStatus.Cancelled;
        CompletedAtUtc = nowUtc;
        CompletionNote = reason;
    }

    private static WorkTask Create(WorkTaskType type, string title, string? description, string branchCode, WorkTaskPriority priority, Guid? relatedResourceId, string createdBy, DateTimeOffset? dueAtUtc, DateTimeOffset nowUtc)
    {
        Guard.Utc(nowUtc, nameof(nowUtc));
        var trimmed = Guard.NotNullOrWhiteSpace(title, OperationsErrors.TitleRequired, "A task needs a title.").Trim();
        return new WorkTask(Guid.CreateVersion7())
        {
            Type = type,
            Title = trimmed.Length > MaxTitleLength ? trimmed[..MaxTitleLength] : trimmed,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim()[..Math.Min(description.Trim().Length, MaxDescriptionLength)],
            BranchCode = Guard.NotNullOrWhiteSpace(branchCode, "task.branch_required", "A task belongs to a branch."),
            Priority = priority,
            Status = WorkTaskStatus.Open,
            RelatedResourceId = relatedResourceId,
            CreatedBy = createdBy,
            CreatedAtUtc = nowUtc,
            DueAtUtc = dueAtUtc,
        };
    }

    private void AssignTo(string subjectId, DateTimeOffset nowUtc)
    {
        AssigneeSubjectId = Guard.NotNullOrWhiteSpace(subjectId, "task.actor_required", "An assignee is required.");
        AssignedAtUtc = nowUtc;
        Status = WorkTaskStatus.Assigned;
    }

    private DomainException Invalid(string action) =>
        new(OperationsErrors.InvalidTaskTransition, $"A {Status} task cannot be {action}.");
}

public enum WorkTaskType
{
    General = 1,
    AccountApproval = 2,
    TransferReview = 3,
}

public enum WorkTaskPriority
{
    Low = 1,
    Normal = 2,
    High = 3,
}

/// <summary>Persisted values; never renumber.</summary>
public enum WorkTaskStatus
{
    Open = 1,
    Assigned = 2,
    InProgress = 3,
    Completed = 4,
    Cancelled = 5,
}
