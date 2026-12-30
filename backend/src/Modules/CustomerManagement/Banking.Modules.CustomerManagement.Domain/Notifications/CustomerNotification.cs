namespace Banking.Modules.CustomerManagement.Domain.Notifications;

/// <summary>Persisted values; never renumber.</summary>
public enum NotificationKind
{
    AccountOpened = 1,
    AccountDeclined = 2,
    AccountClosed = 3,
    ClosureDeclined = 4,
    TransferCompleted = 10,
    TransferDeclined = 11,
    TransferFailed = 12,
    TransferReturned = 13,
    ApplicationApproved = 20,
    ApplicationDeclined = 21,
    InformationRequested = 22,
    DocumentRejected = 23,
}

/// <summary>Something the bank decided that the customer should know. The wording belongs to the user interface.</summary>
public sealed class CustomerNotification
{
    public const int MaxDetailLength = 100;

    private CustomerNotification()
    {
    }

    public CustomerNotification(Guid sourceId, Guid customerId, NotificationKind kind, Guid relatedId, string? detail, DateTimeOffset createdAtUtc)
    {
        Id = Guid.CreateVersion7();
        SourceId = sourceId;
        CustomerId = customerId;
        Kind = kind;
        RelatedId = relatedId;
        Detail = detail;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid Id { get; private set; }

    /// <summary>The event it came from. Unique, so an event delivered twice notifies once.</summary>
    public Guid SourceId { get; private set; }

    public Guid CustomerId { get; private set; }

    public NotificationKind Kind { get; private set; }

    /// <summary>The account, transfer, application or document concerned.</summary>
    public Guid RelatedId { get; private set; }

    /// <summary>What tells it apart: the last digits of an account, the amount of a transfer.</summary>
    public string? Detail { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset? ReadAtUtc { get; private set; }
}
