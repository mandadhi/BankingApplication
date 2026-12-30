using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.Operations.Application.Abstractions;
using Banking.Modules.Operations.Application.DTOs;
using Banking.Modules.Operations.Domain.Tasks;
using Banking.Modules.Operations.Domain.Workforce;
using Microsoft.EntityFrameworkCore;

namespace Banking.Modules.Operations.Infrastructure.Persistence.Repositories;

internal sealed class WorkTaskRepository(OperationsDbContext db) : IWorkTaskRepository
{
    public Task<WorkTask?> GetByIdAsync(Guid taskId, CancellationToken cancellationToken) =>
        db.Tasks.SingleOrDefaultAsync(t => t.Id == taskId, cancellationToken);

    public Task<WorkTask?> FindByResourceAsync(WorkTaskType type, Guid relatedResourceId, CancellationToken cancellationToken) =>
        db.Tasks.SingleOrDefaultAsync(t => t.Type == type && t.RelatedResourceId == relatedResourceId, cancellationToken);

    public async Task<IReadOnlyList<WorkTask>> ListInProgressForAsync(string subjectId, CancellationToken cancellationToken) =>
        await db.Tasks.Where(t => t.AssigneeSubjectId == subjectId && t.Status == WorkTaskStatus.InProgress).ToListAsync(cancellationToken);

    public void Add(WorkTask task) => db.Tasks.Add(task);
}

internal sealed class EmployeeRepository(OperationsDbContext db) : IEmployeeRepository
{
    public Task<Employee?> GetAsync(string subjectId, CancellationToken cancellationToken) =>
        db.Employees.SingleOrDefaultAsync(e => e.Id == subjectId, cancellationToken);
}

internal sealed class BranchTargetRepository(OperationsDbContext db) : IBranchTargetRepository
{
    public Task<BranchTarget?> GetAsync(string branchCode, string month, CancellationToken cancellationToken) =>
        db.BranchTargets.SingleOrDefaultAsync(t => t.BranchCode == branchCode && t.Month == month, cancellationToken);

    public void Add(BranchTarget target) => db.BranchTargets.Add(target);
}

internal sealed class OperationsUnitOfWork(OperationsDbContext db) : IOperationsUnitOfWork
{
    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConflictException("Someone else updated this task. Refresh and try again.", ex);
        }
    }
}

internal sealed class OperationsQueries(OperationsDbContext db) : IOperationsQueries
{
    private static readonly WorkTaskStatus[] Active = [WorkTaskStatus.Assigned, WorkTaskStatus.InProgress];

    public async Task<IReadOnlyList<Branch>> ListBranchesAsync(CancellationToken cancellationToken) =>
        await db.Branches.AsNoTracking().OrderBy(b => b.Id).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Employee>> ListEmployeesAsync(IReadOnlyCollection<string>? branchCodes, CancellationToken cancellationToken)
    {
        var query = db.Employees.AsNoTracking();
        if (branchCodes is not null)
        {
            var branches = branchCodes.ToList();
            query = query.Where(e => e.BranchCode != null && branches.Contains(e.BranchCode));
        }

        return await query.OrderBy(e => e.BranchCode).ThenBy(e => e.FullName).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, Employee>> FindEmployeesAsync(IReadOnlyCollection<string> subjectIds, CancellationToken cancellationToken)
    {
        var ids = subjectIds.ToList();
        return await db.Employees.AsNoTracking().Where(e => ids.Contains(e.Id)).ToDictionaryAsync(e => e.Id, cancellationToken);
    }

    public async Task<WorkTaskDto?> GetTaskAsync(Guid taskId, CancellationToken cancellationToken)
    {
        var task = await db.Tasks.AsNoTracking().SingleOrDefaultAsync(t => t.Id == taskId, cancellationToken);
        return task is null ? null : (await ToDtosAsync([task], cancellationToken))[0];
    }

    public async Task<PagedResult<WorkTaskDto>> ListTasksAsync(TaskListCriteria c, CancellationToken cancellationToken)
    {
        var query = db.Tasks.AsNoTracking();
        if (!c.ScopeIsGlobal)
        {
            var branches = c.ScopeBranchCodes.ToList();
            query = query.Where(t => branches.Contains(t.BranchCode));
        }

        if (c.Status is { } status)
        {
            query = query.Where(t => t.Status == status);
        }

        if (c.Assignee is not null)
        {
            query = query.Where(t => t.AssigneeSubjectId == c.Assignee);
        }

        if (c.BranchCode is not null)
        {
            query = query.Where(t => t.BranchCode == c.BranchCode);
        }

        if (c.Type is { } type)
        {
            query = query.Where(t => t.Type == type);
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderBy(t => t.Status == WorkTaskStatus.Completed || t.Status == WorkTaskStatus.Cancelled)
            .ThenByDescending(t => t.Priority)
            .ThenByDescending(t => t.CreatedAtUtc)
            .Skip((c.Page - 1) * c.PageSize).Take(c.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<WorkTaskDto>(await ToDtosAsync(rows, cancellationToken), c.Page, c.PageSize, total);
    }

    public async Task<IReadOnlyList<WorkTaskDto>> ListOpenTasksAsync(IReadOnlyCollection<string>? branchCodes, int max, CancellationToken cancellationToken)
    {
        var query = db.Tasks.AsNoTracking().Where(t => t.Status == WorkTaskStatus.Open);
        if (branchCodes is not null)
        {
            var branches = branchCodes.ToList();
            query = query.Where(t => branches.Contains(t.BranchCode));
        }

        var rows = await query.OrderByDescending(t => t.Priority).ThenBy(t => t.CreatedAtUtc).Take(max).ToListAsync(cancellationToken);
        return await ToDtosAsync(rows, cancellationToken);
    }

    public async Task<IReadOnlyList<WorkTaskDto>> ListActiveTasksForAsync(IReadOnlyCollection<string> subjectIds, CancellationToken cancellationToken)
    {
        var subjects = subjectIds.ToList();
        var rows = await db.Tasks.AsNoTracking()
            .Where(t => t.AssigneeSubjectId != null && subjects.Contains(t.AssigneeSubjectId) && Active.Contains(t.Status))
            .OrderByDescending(t => t.Status).ThenByDescending(t => t.Priority).ThenBy(t => t.CreatedAtUtc)
            .ToListAsync(cancellationToken);
        return await ToDtosAsync(rows, cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, int>> CountCompletedSinceAsync(IReadOnlyCollection<string>? branchCodes, DateTimeOffset sinceUtc, CancellationToken cancellationToken)
    {
        var query = db.Tasks.AsNoTracking().Where(t => t.Status == WorkTaskStatus.Completed && t.CompletedAtUtc >= sinceUtc && t.CompletedBy != null);
        if (branchCodes is not null)
        {
            var branches = branchCodes.ToList();
            query = query.Where(t => branches.Contains(t.BranchCode));
        }

        return await query.GroupBy(t => t.CompletedBy!).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);
    }

    public async Task<IReadOnlyList<BranchTarget>> ListTargetsAsync(string month, CancellationToken cancellationToken) =>
        await db.BranchTargets.AsNoTracking().Where(t => t.Month == month).ToListAsync(cancellationToken);

    public async Task<TaskCounts> GetTaskCountsAsync(DateTimeOffset dayStartUtc, DateTimeOffset monthStartUtc, CancellationToken cancellationToken)
    {
        var tasks = db.Tasks.AsNoTracking();
        var open = await tasks.CountAsync(t => t.Status == WorkTaskStatus.Open || t.Status == WorkTaskStatus.Assigned, cancellationToken);
        var inProgress = await tasks.CountAsync(t => t.Status == WorkTaskStatus.InProgress, cancellationToken);
        var completedToday = await tasks.CountAsync(t => t.Status == WorkTaskStatus.Completed && t.CompletedAtUtc >= dayStartUtc, cancellationToken);
        var durations = await tasks
            .Where(t => t.Status == WorkTaskStatus.Completed && t.CompletedAtUtc >= monthStartUtc)
            .Select(t => new { t.CreatedAtUtc, t.CompletedAtUtc })
            .ToListAsync(cancellationToken);
        double? average = durations.Count == 0 ? null : Math.Round(durations.Average(d => (d.CompletedAtUtc!.Value - d.CreatedAtUtc).TotalMinutes), 1);
        return new TaskCounts(open, inProgress, completedToday, average);
    }

    public async Task<IReadOnlyDictionary<string, int>> CountOpenTasksByBranchAsync(CancellationToken cancellationToken) =>
        await db.Tasks.AsNoTracking()
            .Where(t => t.Status == WorkTaskStatus.Open || t.Status == WorkTaskStatus.Assigned || t.Status == WorkTaskStatus.InProgress)
            .GroupBy(t => t.BranchCode).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken);

    private async Task<IReadOnlyList<WorkTaskDto>> ToDtosAsync(IReadOnlyList<WorkTask> tasks, CancellationToken cancellationToken)
    {
        var assignees = tasks.Select(t => t.AssigneeSubjectId).OfType<string>().Distinct().ToList();
        var names = assignees.Count == 0
            ? new Dictionary<string, string>()
            : await db.Employees.AsNoTracking().Where(e => assignees.Contains(e.Id)).ToDictionaryAsync(e => e.Id, e => e.FullName, cancellationToken);
        return tasks.Select(t => new WorkTaskDto(
            t.Id, t.Type.ToString(), t.Title, t.Description, t.BranchCode, t.Priority.ToString(), t.Status.ToString(), t.RelatedResourceId,
            t.AssigneeSubjectId, t.AssigneeSubjectId is null ? null : names.GetValueOrDefault(t.AssigneeSubjectId, t.AssigneeSubjectId),
            t.CreatedBy, t.CreatedAtUtc, t.AssignedAtUtc, t.StartedAtUtc, t.CompletedAtUtc, t.CompletedBy, t.CompletionNote, t.DueAtUtc)).ToList();
    }
}
