namespace Banking.BuildingBlocks.Application.Auditing;

/// <summary>Writes tamper-evident business audit records to the platform audit store.</summary>
public interface IAuditTrail
{
    Task RecordAsync(AuditRecord record, CancellationToken cancellationToken);
}

/// <summary>
/// One audited operation. Contains no request payload: payloads may carry personal data and full account numbers.
/// </summary>
public sealed record AuditRecord(
    string Action,
    string Module,
    AuditOutcome Outcome,
    string? ActorSubjectId,
    string? ResourceId,
    string? CorrelationId,
    DateTimeOffset OccurredOnUtc,
    string? FailureReason);

public enum AuditOutcome
{
    Succeeded = 1,
    Failed = 2,
    Denied = 3,
}

/// <summary>Optional: a command can name the resource it acts on so the audit record carries it.</summary>
public interface IAuditableRequest
{
    string? AuditResourceId { get; }
}

/// <summary>Supplies the correlation identifier of the current operation (HTTP request, outbox batch).</summary>
public interface ICorrelationContext
{
    string? CorrelationId { get; }
}
