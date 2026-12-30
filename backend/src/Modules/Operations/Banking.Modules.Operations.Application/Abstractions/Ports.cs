using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.Operations.Domain.Tasks;
using Banking.Modules.Operations.Domain.Workforce;

namespace Banking.Modules.Operations.Application.Abstractions;

public interface IWorkTaskRepository
{
    Task<WorkTask?> GetByIdAsync(Guid taskId, CancellationToken cancellationToken);

    Task<WorkTask?> FindByResourceAsync(WorkTaskType type, Guid relatedResourceId, CancellationToken cancellationToken);

    Task<IReadOnlyList<WorkTask>> ListInProgressForAsync(string subjectId, CancellationToken cancellationToken);

    void Add(WorkTask task);
}

public interface IEmployeeRepository
{
    Task<Employee?> GetAsync(string subjectId, CancellationToken cancellationToken);
}

public interface IBranchTargetRepository
{
    Task<BranchTarget?> GetAsync(string branchCode, string month, CancellationToken cancellationToken);

    void Add(BranchTarget target);
}

public interface IOperationsUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>Task list filter. Scope branches come from the caller's access profile; filters only narrow them.</summary>
public sealed record TaskListCriteria(
    bool ScopeIsGlobal,
    IReadOnlyCollection<string> ScopeBranchCodes,
    WorkTaskStatus? Status,
    string? Assignee,
    string? BranchCode,
    WorkTaskType? Type,
    int Page,
    int PageSize);

/// <summary>No-tracking read side. Task projections carry the assignee's display name.</summary>
public interface IOperationsQueries
{
    Task<IReadOnlyList<Branch>> ListBranchesAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Employee>> ListEmployeesAsync(IReadOnlyCollection<string>? branchCodes, CancellationToken cancellationToken);

    /// <summary>Employees by subject id, whatever their branch.</summary>
    Task<IReadOnlyDictionary<string, Employee>> FindEmployeesAsync(IReadOnlyCollection<string> subjectIds, CancellationToken cancellationToken);

    Task<DTOs.WorkTaskDto?> GetTaskAsync(Guid taskId, CancellationToken cancellationToken);

    Task<PagedResult<DTOs.WorkTaskDto>> ListTasksAsync(TaskListCriteria criteria, CancellationToken cancellationToken);

    /// <summary>Open (unassigned) tasks in the given branches; all branches when null.</summary>
    Task<IReadOnlyList<DTOs.WorkTaskDto>> ListOpenTasksAsync(IReadOnlyCollection<string>? branchCodes, int max, CancellationToken cancellationToken);

    /// <summary>Assigned and in-progress tasks of the given employees.</summary>
    Task<IReadOnlyList<DTOs.WorkTaskDto>> ListActiveTasksForAsync(IReadOnlyCollection<string> subjectIds, CancellationToken cancellationToken);

    /// <summary>Completed-task counts since <paramref name="sinceUtc"/>, per completing subject.</summary>
    Task<IReadOnlyDictionary<string, int>> CountCompletedSinceAsync(IReadOnlyCollection<string>? branchCodes, DateTimeOffset sinceUtc, CancellationToken cancellationToken);

    Task<IReadOnlyList<BranchTarget>> ListTargetsAsync(string month, CancellationToken cancellationToken);

    Task<TaskCounts> GetTaskCountsAsync(DateTimeOffset dayStartUtc, DateTimeOffset monthStartUtc, CancellationToken cancellationToken);

    /// <summary>Open and in-progress task counts per branch.</summary>
    Task<IReadOnlyDictionary<string, int>> CountOpenTasksByBranchAsync(CancellationToken cancellationToken);
}

public sealed record TaskCounts(int Open, int InProgress, int CompletedToday, double? AverageCompletionMinutes);
