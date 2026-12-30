using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.Operations.Application.Abstractions;
using Banking.Modules.Operations.Application.Authorization;
using Banking.Modules.Operations.Application.DTOs;
using FluentValidation;
using MediatR;

namespace Banking.Modules.Operations.Application.Features.Tasks;

/// <summary>The employee's own queue: current task, assigned tasks, and open tasks of their branches.</summary>
[RequiresPermission(OperationsPermissions.WorkTasks)]
public sealed record GetMyWorkQuery : IQuery<MyWorkDto>;

[RequiresPermission(OperationsPermissions.WorkTasks)]
public sealed record ClaimTaskCommand(Guid TaskId) : ICommand<WorkTaskDto>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => TaskId.ToString();
}

[RequiresPermission(OperationsPermissions.WorkTasks)]
public sealed record StartTaskCommand(Guid TaskId) : ICommand<WorkTaskDto>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => TaskId.ToString();
}

[RequiresPermission(OperationsPermissions.WorkTasks)]
public sealed record ReleaseTaskCommand(Guid TaskId) : ICommand<WorkTaskDto>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => TaskId.ToString();
}

[RequiresPermission(OperationsPermissions.WorkTasks)]
public sealed record CompleteTaskCommand(Guid TaskId, string? Note) : ICommand<WorkTaskDto>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => TaskId.ToString();
}

internal sealed class GetMyWorkHandler(ICurrentUser currentUser, IOperationsQueries queries, TimeProvider time) : IRequestHandler<GetMyWorkQuery, MyWorkDto>
{
    public async Task<MyWorkDto> Handle(GetMyWorkQuery query, CancellationToken cancellationToken)
    {
        var me = currentUser.SubjectId!;
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        var mine = await queries.ListActiveTasksForAsync([me], cancellationToken);
        var available = scope.IsGlobal || scope.BranchCodes.Count > 0
            ? await queries.ListOpenTasksAsync(scope.IsGlobal ? null : scope.BranchCodes.ToArray(), 50, cancellationToken)
            : [];
        var dayStart = new DateTimeOffset(time.GetUtcNow().UtcDateTime.Date, TimeSpan.Zero);
        var completed = await queries.CountCompletedSinceAsync(null, dayStart, cancellationToken);
        return new MyWorkDto(
            mine.FirstOrDefault(t => t.Status == "InProgress"),
            mine.Where(t => t.Status == "Assigned").ToList(),
            available,
            completed.GetValueOrDefault(me));
    }
}

internal sealed class ClaimTaskHandler(TaskWorkspace workspace) : IRequestHandler<ClaimTaskCommand, WorkTaskDto>
{
    public async Task<WorkTaskDto> Handle(ClaimTaskCommand command, CancellationToken cancellationToken)
    {
        var task = await workspace.LoadAsync(command.TaskId, cancellationToken);
        task.Claim(workspace.Me, workspace.Now);
        return await workspace.SaveAsync(task, workspace.Me, cancellationToken);
    }
}

internal sealed class StartTaskHandler(TaskWorkspace workspace) : IRequestHandler<StartTaskCommand, WorkTaskDto>
{
    public async Task<WorkTaskDto> Handle(StartTaskCommand command, CancellationToken cancellationToken)
    {
        var task = await workspace.LoadAsync(command.TaskId, cancellationToken);
        await workspace.PauseOtherWorkAsync(workspace.Me, task.Id, cancellationToken);
        task.Start(workspace.Me, workspace.Now);
        return await workspace.SaveAsync(task, workspace.Me, cancellationToken);
    }
}

internal sealed class ReleaseTaskHandler(TaskWorkspace workspace) : IRequestHandler<ReleaseTaskCommand, WorkTaskDto>
{
    public async Task<WorkTaskDto> Handle(ReleaseTaskCommand command, CancellationToken cancellationToken)
    {
        var task = await workspace.LoadAsync(command.TaskId, cancellationToken);
        task.Release(workspace.Me);
        return await workspace.SaveAsync(task, workspace.Me, cancellationToken);
    }
}

internal sealed class CompleteTaskHandler(TaskWorkspace workspace) : IRequestHandler<CompleteTaskCommand, WorkTaskDto>
{
    public async Task<WorkTaskDto> Handle(CompleteTaskCommand command, CancellationToken cancellationToken)
    {
        var task = await workspace.LoadAsync(command.TaskId, cancellationToken);
        if (task.AssigneeSubjectId is not null && task.AssigneeSubjectId != workspace.Me && !workspace.CanManage)
        {
            throw new ForbiddenAccessException("Only the assignee or a manager can complete this task.");
        }

        task.Complete(workspace.Me, command.Note, workspace.Now);
        return await workspace.SaveAsync(task, workspace.Me, cancellationToken);
    }
}

internal sealed class CompleteTaskValidator : AbstractValidator<CompleteTaskCommand>
{
    public CompleteTaskValidator() => RuleFor(c => c.Note).MaximumLength(500);
}
