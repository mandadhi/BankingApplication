using Banking.BuildingBlocks.Application.Auditing;

namespace Banking.Platform.Audit;

/// <summary>Append-only audit row. The application never updates or deletes audit rows.</summary>
public sealed class AuditEntry
{
    private AuditEntry()
    {
    }

    public long Id { get; private set; }

    public string Action { get; private set; } = string.Empty;

    public string Module { get; private set; } = string.Empty;

    public AuditOutcome Outcome { get; private set; }

    public string? ActorSubjectId { get; private set; }

    public string? ResourceId { get; private set; }

    public string? CorrelationId { get; private set; }

    public DateTimeOffset OccurredOnUtc { get; private set; }

    public string? FailureReason { get; private set; }

    public static AuditEntry From(AuditRecord record) => new()
    {
        Action = Truncate(record.Action, 200)!,
        Module = Truncate(record.Module, 100)!,
        Outcome = record.Outcome,
        ActorSubjectId = Truncate(record.ActorSubjectId, 200),
        ResourceId = Truncate(record.ResourceId, 100),
        CorrelationId = Truncate(record.CorrelationId, 64),
        OccurredOnUtc = record.OccurredOnUtc,
        FailureReason = Truncate(record.FailureReason, 200),
    };

    private static string? Truncate(string? value, int max) => value is null || value.Length <= max ? value : value[..max];
}
