using Asp.Versioning;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.Operations.Application.DTOs;
using Banking.Modules.Operations.Application.Features.Insights;
using Banking.Modules.Operations.Application.Features.Tasks;
using Banking.Modules.Operations.Application.Features.Team;
using Banking.Modules.Operations.Domain.Tasks;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Banking.Modules.Operations.Presentation;

[ApiController]
[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/tasks")]
[Produces("application/json")]
[Tags("Tasks")]
public sealed class TasksController(ISender sender) : ControllerBase
{
    [HttpGet("my")]
    [ProducesResponseType<MyWorkDto>(StatusCodes.Status200OK)]
    public Task<MyWorkDto> MyWork(CancellationToken cancellationToken) => sender.Send(new GetMyWorkQuery(), cancellationToken);

    [HttpPost("{taskId:guid}/claim")]
    [ProducesResponseType<WorkTaskDto>(StatusCodes.Status200OK)]
    public Task<WorkTaskDto> Claim(Guid taskId, CancellationToken cancellationToken) => sender.Send(new ClaimTaskCommand(taskId), cancellationToken);

    [HttpPost("{taskId:guid}/start")]
    [ProducesResponseType<WorkTaskDto>(StatusCodes.Status200OK)]
    public Task<WorkTaskDto> Start(Guid taskId, CancellationToken cancellationToken) => sender.Send(new StartTaskCommand(taskId), cancellationToken);

    [HttpPost("{taskId:guid}/release")]
    [ProducesResponseType<WorkTaskDto>(StatusCodes.Status200OK)]
    public Task<WorkTaskDto> Release(Guid taskId, CancellationToken cancellationToken) => sender.Send(new ReleaseTaskCommand(taskId), cancellationToken);

    [HttpPost("{taskId:guid}/complete")]
    [ProducesResponseType<WorkTaskDto>(StatusCodes.Status200OK)]
    public Task<WorkTaskDto> Complete(Guid taskId, [FromBody] CompleteTaskRequest? request, CancellationToken cancellationToken) =>
        sender.Send(new CompleteTaskCommand(taskId, request?.Note), cancellationToken);

    [HttpGet]
    [ProducesResponseType<PagedResult<WorkTaskDto>>(StatusCodes.Status200OK)]
    public Task<PagedResult<WorkTaskDto>> List(
        [FromQuery] WorkTaskStatus? status,
        [FromQuery] string? assignee,
        [FromQuery] string? branchCode,
        [FromQuery] WorkTaskType? type,
        CancellationToken cancellationToken,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = Paging.DefaultPageSize) =>
        sender.Send(new ListTasksQuery(status, assignee, branchCode, type, page, pageSize), cancellationToken);

    [HttpPost]
    [Consumes("application/json")]
    [ProducesResponseType<WorkTaskDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<WorkTaskDto>> Create(CreateTaskRequest request, CancellationToken cancellationToken)
    {
        var task = await sender.Send(
            new CreateTaskCommand(request.Title, request.Description, request.BranchCode, request.Priority, request.AssigneeSubjectId, request.DueAtUtc),
            cancellationToken);
        return StatusCode(StatusCodes.Status201Created, task);
    }

    [HttpPost("{taskId:guid}/assign")]
    [Consumes("application/json")]
    [ProducesResponseType<WorkTaskDto>(StatusCodes.Status200OK)]
    public Task<WorkTaskDto> Assign(Guid taskId, AssignTaskRequest request, CancellationToken cancellationToken) =>
        sender.Send(new AssignTaskCommand(taskId, request.AssigneeSubjectId), cancellationToken);
}

[ApiController]
[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}")]
[Produces("application/json")]
[Tags("Operations")]
public sealed class OperationsController(ISender sender) : ControllerBase
{
    [HttpGet("branches")]
    [ProducesResponseType<IReadOnlyList<BranchDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<BranchDto>> Branches(CancellationToken cancellationToken) => sender.Send(new ListBranchesQuery(), cancellationToken);

    [HttpGet("team")]
    [ProducesResponseType<TeamBoardDto>(StatusCodes.Status200OK)]
    public Task<TeamBoardDto> Team(CancellationToken cancellationToken) => sender.Send(new GetTeamBoardQuery(), cancellationToken);

    [HttpGet("employees")]
    [ProducesResponseType<IReadOnlyList<EmployeeDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<EmployeeDto>> Employees(CancellationToken cancellationToken) => sender.Send(new ListEmployeesQuery(), cancellationToken);

    [HttpGet("insights/overview")]
    [ProducesResponseType<InsightsOverviewDto>(StatusCodes.Status200OK)]
    public Task<InsightsOverviewDto> Overview(CancellationToken cancellationToken) => sender.Send(new GetInsightsOverviewQuery(), cancellationToken);

    [HttpGet("insights/branches")]
    [ProducesResponseType<IReadOnlyList<BranchPerformanceDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<BranchPerformanceDto>> BranchPerformance([FromQuery] string? month, CancellationToken cancellationToken) =>
        sender.Send(new GetBranchPerformanceQuery(month), cancellationToken);

    [HttpGet("targets")]
    [ProducesResponseType<IReadOnlyList<BranchTargetDto>>(StatusCodes.Status200OK)]
    public Task<IReadOnlyList<BranchTargetDto>> Targets([FromQuery] string month, CancellationToken cancellationToken) =>
        sender.Send(new GetTargetsQuery(month), cancellationToken);

    [HttpPut("targets")]
    [Consumes("application/json")]
    [ProducesResponseType<BranchTargetDto>(StatusCodes.Status200OK)]
    public Task<BranchTargetDto> SetTarget(BranchTargetDto request, CancellationToken cancellationToken) =>
        sender.Send(new SetTargetCommand(request.BranchCode, request.Month, request.NewAccountsTarget, request.TransactionsTarget), cancellationToken);
}

public sealed record CompleteTaskRequest(string? Note);

public sealed record CreateTaskRequest(string Title, string? Description, string BranchCode, WorkTaskPriority Priority, string? AssigneeSubjectId, DateTimeOffset? DueAtUtc);

public sealed record AssignTaskRequest(string AssigneeSubjectId);
