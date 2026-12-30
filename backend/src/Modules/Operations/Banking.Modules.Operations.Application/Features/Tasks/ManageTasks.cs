using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.Operations.Application.Abstractions;
using Banking.Modules.Operations.Application.Authorization;
using Banking.Modules.Operations.Application.DTOs;
using Banking.Modules.Operations.Domain;
using Banking.Modules.Operations.Domain.Tasks;
using FluentValidation;
using MediatR;

namespace Banking.Modules.Operations.Application.Features.Tasks;

[RequiresPermission(OperationsPermissions.ManageTasks)]
public sealed record ListTasksQuery(
    WorkTaskStatus? Status,
    string? Assignee,
    string? BranchCode,
    WorkTaskType? Type,
    int Page = 1,
    int PageSize = Paging.DefaultPageSize) : IQuery<PagedResult<WorkTaskDto>>;

/// <summary>A manager creates a general task for their branch, optionally assigning it straight away.</summary>
[RequiresPermission(OperationsPermissions.ManageTasks)]
public sealed record CreateTaskCommand(
    string Title,
    string? Description,
    string BranchCode,
    WorkTaskPriority Priority,
    string? AssigneeSubjectId,
    DateTimeOffset? DueAtUtc) : ICommand<WorkTaskDto>;

[RequiresPermission(OperationsPermissions.ManageTasks)]
public sealed record AssignTaskCommand(Guid TaskId, string AssigneeSubjectId) : ICommand<WorkTaskDto>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => TaskId.ToString();
}

internal sealed class ListTasksHandler(ICurrentUser currentUser, IOperationsQueries queries) : IRequestHandler<ListTasksQuery, PagedResult<WorkTaskDto>>
{
    public async Task<PagedResult<WorkTaskDto>> Handle(ListTasksQuery query, CancellationToken cancellationToken)
    {
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        return await queries.ListTasksAsync(
            new TaskListCriteria(scope.IsGlobal, scope.BranchCodes.ToArray(), query.Status, query.Assignee, query.BranchCode?.ToUpperInvariant(), query.Type, query.Page, query.PageSize),
            cancellationToken);
    }
}

internal sealed class CreateTaskHandler(
    ICurrentUser currentUser,
    IWorkTaskRepository tasks,
    AssigneeValidator assignees,
    TaskWorkspace workspace) : IRequestHandler<CreateTaskCommand, WorkTaskDto>
{
    public async Task<WorkTaskDto> Handle(CreateTaskCommand command, CancellationToken cancellationToken)
    {
        var branch = command.BranchCode.ToUpperInvariant();
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        if (!scope.CanAccessBranch(branch))
        {
            throw new ForbiddenAccessException("You can only create tasks for branches you manage.");
        }

        var task = WorkTask.CreateGeneral(command.Title, command.Description, branch, command.Priority, workspace.Me, command.DueAtUtc, workspace.Now);
        if (!string.IsNullOrWhiteSpace(command.AssigneeSubjectId))
        {
            await assignees.EnsureCanTakeAsync(command.AssigneeSubjectId, branch, cancellationToken);
            task.Assign(command.AssigneeSubjectId, workspace.Now);
        }

        tasks.Add(task);
        return await workspace.SaveAsync(task, workspace.Me, cancellationToken);
    }
}

internal sealed class AssignTaskHandler(TaskWorkspace workspace, AssigneeValidator assignees) : IRequestHandler<AssignTaskCommand, WorkTaskDto>
{
    public async Task<WorkTaskDto> Handle(AssignTaskCommand command, CancellationToken cancellationToken)
    {
        var task = await workspace.LoadAsync(command.TaskId, cancellationToken);
        await assignees.EnsureCanTakeAsync(command.AssigneeSubjectId, task.BranchCode, cancellationToken);
        task.Assign(command.AssigneeSubjectId, workspace.Now);
        return await workspace.SaveAsync(task, workspace.Me, cancellationToken);
    }
}

/// <summary>Tasks go to active employees of the task's branch.</summary>
internal sealed class AssigneeValidator(IEmployeeRepository employees)
{
    public async Task EnsureCanTakeAsync(string subjectId, string branchCode, CancellationToken cancellationToken)
    {
        var employee = await employees.GetAsync(subjectId, cancellationToken);
        if (employee is not { IsActive: true } || employee.BranchCode != branchCode)
        {
            throw new DomainException(OperationsErrors.AssigneeNotInBranch, "Tasks can only be assigned to active employees of the task's branch.");
        }
    }
}

internal sealed class ListTasksValidator : AbstractValidator<ListTasksQuery>
{
    public ListTasksValidator()
    {
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
        RuleFor(q => q.Status).IsInEnum().When(q => q.Status.HasValue);
        RuleFor(q => q.Type).IsInEnum().When(q => q.Type.HasValue);
    }
}

internal sealed class CreateTaskValidator : AbstractValidator<CreateTaskCommand>
{
    public CreateTaskValidator()
    {
        RuleFor(c => c.Title).NotEmpty().MaximumLength(WorkTask.MaxTitleLength);
        RuleFor(c => c.Description).MaximumLength(WorkTask.MaxDescriptionLength);
        RuleFor(c => c.BranchCode).NotEmpty().Matches("^[A-Za-z0-9]{3,10}$");
        RuleFor(c => c.Priority).IsInEnum();
        RuleFor(c => c.AssigneeSubjectId).MaximumLength(200);
    }
}

internal sealed class AssignTaskValidator : AbstractValidator<AssignTaskCommand>
{
    public AssignTaskValidator() => RuleFor(c => c.AssigneeSubjectId).NotEmpty().MaximumLength(200);
}
