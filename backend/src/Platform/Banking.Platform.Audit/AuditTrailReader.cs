using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.BuildingBlocks.Application.Security;
using Microsoft.EntityFrameworkCore;

namespace Banking.Platform.Audit;

/// <summary>Reading the audit trail is the auditor's job alone: the people whose actions it records do not review it.</summary>
public static class AuditPermissions
{
    public const string Read = "audit.read";
}

internal sealed class AuditPermissionProvider : IModulePermissionProvider
{
    public IEnumerable<PermissionGrant> GetGrants() => [new(PlatformRoles.Auditor, AuditPermissions.Read)];
}

/// <param name="Outcome">Only this outcome.</param>
/// <param name="Actor">Exact subject id.</param>
/// <param name="From">First UTC day, inclusive.</param>
/// <param name="To">Last UTC day, inclusive.</param>
public sealed record AuditFilter(AuditOutcome? Outcome, string? Actor, DateOnly? From, DateOnly? To);

public sealed record AuditEntryDto(
    long Id, DateTimeOffset OccurredOnUtc, string Action, string Module, string Outcome, string? Actor, string? ResourceId, string? CorrelationId, string? FailureReason);

public sealed record AuditSummaryDto(int Succeeded, int Failed, int Denied);

/// <summary>Read-only view of the platform audit trail.</summary>
public sealed class AuditTrailReader(AuditDbContext db)
{
    public async Task<PagedResult<AuditEntryDto>> ListAsync(AuditFilter filter, int page, int pageSize, CancellationToken cancellationToken)
    {
        var query = Matching(filter);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(e => e.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return new PagedResult<AuditEntryDto>(
            [.. rows.Select(e => new AuditEntryDto(
                e.Id, e.OccurredOnUtc, e.Action, e.Module, e.Outcome.ToString(), e.ActorSubjectId, e.ResourceId, e.CorrelationId, e.FailureReason))],
            page, pageSize, total);
    }

    public async Task<AuditSummaryDto> SummarizeAsync(AuditFilter filter, CancellationToken cancellationToken)
    {
        var counts = await Matching(filter).GroupBy(e => e.Outcome).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);
        return new AuditSummaryDto(
            counts.GetValueOrDefault(AuditOutcome.Succeeded), counts.GetValueOrDefault(AuditOutcome.Failed), counts.GetValueOrDefault(AuditOutcome.Denied));
    }

    private IQueryable<AuditEntry> Matching(AuditFilter filter)
    {
        var query = db.AuditEntries.AsNoTracking();
        if (filter.Outcome is { } outcome)
        {
            query = query.Where(e => e.Outcome == outcome);
        }

        if (!string.IsNullOrWhiteSpace(filter.Actor))
        {
            var actor = filter.Actor.Trim();
            query = query.Where(e => e.ActorSubjectId == actor);
        }

        if (filter.From is { } from)
        {
            var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            query = query.Where(e => e.OccurredOnUtc >= start);
        }

        if (filter.To is { } to)
        {
            var end = new DateTimeOffset(to.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero).AddDays(1);
            query = query.Where(e => e.OccurredOnUtc < end);
        }

        return query;
    }
}
