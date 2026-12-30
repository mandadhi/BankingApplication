using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using MediatR;

namespace Banking.BuildingBlocks.Application.Behaviors;

/// <summary>
/// Audits every command (succeeded / failed / denied) and every denied query. Successful queries are not audited
/// here; read-access auditing of sensitive data is a per-use-case decision.
/// </summary>
public sealed class AuditBehavior<TRequest, TResponse>(
    IAuditTrail auditTrail,
    ICurrentUser currentUser,
    ICorrelationContext correlation,
    TimeProvider timeProvider)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var isCommand = request is IBaseCommand;
        try
        {
            var response = await next(cancellationToken);
            if (isCommand)
            {
                await RecordAsync(request, response, AuditOutcome.Succeeded, null, cancellationToken);
            }

            return response;
        }
        catch (ForbiddenAccessException)
        {
            await RecordAsync(request, default, AuditOutcome.Denied, "forbidden", CancellationToken.None);
            throw;
        }
        catch (Exception ex) when (isCommand)
        {
            await RecordAsync(request, default, AuditOutcome.Failed, ex.GetType().Name, CancellationToken.None);
            throw;
        }
    }

    private Task RecordAsync(TRequest request, TResponse? response, AuditOutcome outcome, string? reason, CancellationToken ct)
    {
        var resourceId = (request as IAuditableRequest)?.AuditResourceId ?? (response as IAuditableRequest)?.AuditResourceId;
        var record = new AuditRecord(
            Action: typeof(TRequest).Name,
            Module: ResolveModule(typeof(TRequest)),
            Outcome: outcome,
            ActorSubjectId: currentUser.SubjectId,
            ResourceId: resourceId,
            CorrelationId: correlation.CorrelationId,
            OccurredOnUtc: timeProvider.GetUtcNow(),
            FailureReason: reason);
        return auditTrail.RecordAsync(record, ct);
    }

    // Banking.Modules.{Module}.Application.X -> {Module}
    private static string ResolveModule(Type requestType)
    {
        var parts = (requestType.Namespace ?? string.Empty).Split('.');
        return parts.Length > 2 && parts[1] == "Modules" ? parts[2] : "Platform";
    }
}
