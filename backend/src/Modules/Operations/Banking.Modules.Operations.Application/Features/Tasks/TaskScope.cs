using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.Operations.Application.Abstractions;
using Banking.Modules.Operations.Application.DTOs;
using Banking.Modules.Operations.Domain.Tasks;

namespace Banking.Modules.Operations.Application.Features.Tasks;

/// <summary>Loads tasks the caller may act on and records employee activity.</summary>
internal sealed class TaskWorkspace(
    ICurrentUser currentUser,
    IWorkTaskRepository tasks,
    IEmployeeRepository employees,
    IOperationsQueries queries,
    IOperationsUnitOfWork unitOfWork,
    TimeProvider time)
{
    public string Me => currentUser.SubjectId!;

    public DateTimeOffset Now => time.GetUtcNow();

    public bool CanManage => currentUser.HasPermission(Authorization.OperationsPermissions.ManageTasks);

    public async Task<WorkTask> LoadAsync(Guid taskId, CancellationToken cancellationToken)
    {
        var task = await tasks.GetByIdAsync(taskId, cancellationToken);
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        if (task is null || !scope.CanAccessBranch(task.BranchCode))
        {
            throw new NotFoundException("Task", taskId);
        }

        return task;
    }

    /// <summary>One task in progress per employee: starting a task pauses the others.</summary>
    public async Task PauseOtherWorkAsync(string subjectId, Guid exceptTaskId, CancellationToken cancellationToken)
    {
        foreach (var other in await tasks.ListInProgressForAsync(subjectId, cancellationToken))
        {
            if (other.Id != exceptTaskId)
            {
                other.Pause();
            }
        }
    }

    public async Task<WorkTaskDto> SaveAsync(WorkTask task, string actor, CancellationToken cancellationToken)
    {
        (await employees.GetAsync(actor, cancellationToken))?.RecordActivity(Now);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await queries.GetTaskAsync(task.Id, cancellationToken))!;
    }
}
