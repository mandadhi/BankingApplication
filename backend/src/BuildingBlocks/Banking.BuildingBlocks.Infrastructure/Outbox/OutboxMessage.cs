namespace Banking.BuildingBlocks.Infrastructure.Outbox;

/// <summary>
/// An integration event waiting to be published. Written in the same SaveChanges as the aggregate change that
/// raised it, so state change and event publication are atomic (transactional outbox).
/// Every module has its own outbox table inside its own schema.
/// </summary>
public sealed class OutboxMessage
{
    public const int MaxErrorLength = 2000;

    private OutboxMessage()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Registered contract name of the event (its full type name), resolved by the event type registry.</summary>
    public string Type { get; private set; } = string.Empty;

    public string Content { get; private set; } = string.Empty;

    public DateTimeOffset OccurredOnUtc { get; private set; }

    public string? CorrelationId { get; private set; }

    public DateTimeOffset? ProcessedOnUtc { get; private set; }

    public int AttemptCount { get; private set; }

    public string? LastError { get; private set; }

    public static OutboxMessage Create(Guid id, string type, string content, DateTimeOffset occurredOnUtc, string? correlationId) =>
        new()
        {
            Id = id,
            Type = type,
            Content = content,
            OccurredOnUtc = occurredOnUtc,
            CorrelationId = correlationId,
        };

    public void MarkProcessed(DateTimeOffset processedOnUtc)
    {
        ProcessedOnUtc = processedOnUtc;
        LastError = null;
    }

    public void MarkFailed(string error)
    {
        AttemptCount++;
        LastError = error.Length > MaxErrorLength ? error[..MaxErrorLength] : error;
    }
}
