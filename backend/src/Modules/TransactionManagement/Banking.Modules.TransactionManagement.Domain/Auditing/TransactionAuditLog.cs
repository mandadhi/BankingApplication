namespace Banking.Modules.TransactionManagement.Domain.Auditing;

/// <summary>Persisted values; never renumber.</summary>
public enum TransactionAuditAction
{
    Completed = 1,
    Failed = 2,
    Reversed = 3,
    LimitChanged = 4,
    Imported = 5,
}

/// <summary>
/// Append-only record of what happened to a transaction or a limit, written in the same database transaction as the
/// change itself. Details never contain personal data or full account numbers.
/// </summary>
public sealed class TransactionAuditLog
{
    public const int MaxDetailsLength = 1000;

    private TransactionAuditLog()
    {
    }

    public TransactionAuditLog(TransactionAuditAction action, Guid? transactionId, string? reference, string actor, string? details, string? correlationId, DateTimeOffset occurredAtUtc)
    {
        Id = Guid.CreateVersion7();
        Action = action;
        TransactionId = transactionId;
        Reference = reference;
        Actor = actor;
        Details = details?.Length > MaxDetailsLength ? details[..MaxDetailsLength] : details;
        CorrelationId = correlationId;
        OccurredAtUtc = occurredAtUtc;
    }

    public Guid Id { get; private set; }

    public TransactionAuditAction Action { get; private set; }

    public Guid? TransactionId { get; private set; }

    public string? Reference { get; private set; }

    public string Actor { get; private set; } = string.Empty;

    public string? Details { get; private set; }

    public string? CorrelationId { get; private set; }

    public DateTimeOffset OccurredAtUtc { get; private set; }
}
