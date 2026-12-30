using Banking.BuildingBlocks.Application.Auditing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Banking.Platform.Audit;

/// <summary>
/// Writes audit records through a dedicated DbContext in its own scope, so an audit write never shares (or
/// accidentally commits) a module's unit of work. Trade-off: the audit write is not atomic with the business
/// change. A failed audit write is logged at Critical for alerting and does not undo a committed business change.
/// </summary>
public sealed partial class DatabaseAuditTrail(IServiceScopeFactory scopeFactory, ILogger<DatabaseAuditTrail> logger) : IAuditTrail
{
    public async Task RecordAsync(AuditRecord record, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AuditDbContext>();
            db.AuditEntries.Add(AuditEntry.From(record));
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogAuditWriteFailed(logger, ex, record.Action, record.Outcome, record.CorrelationId);
        }
    }

    [LoggerMessage(Level = LogLevel.Critical, Message = "Audit write failed for {Action} ({Outcome}), correlation {CorrelationId}")]
    private static partial void LogAuditWriteFailed(ILogger logger, Exception exception, string action, AuditOutcome outcome, string? correlationId);
}
