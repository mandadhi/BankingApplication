using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.Operations.Application.Abstractions;
using Banking.Modules.Operations.Application.Authorization;
using Banking.Modules.Operations.Application.DTOs;
using Banking.Modules.Operations.Domain.Workforce;
using MediatR;

namespace Banking.Modules.Operations.Application.Features.Team;

/// <summary>Who is doing what right now in the manager's branches (all branches for bank-wide roles).</summary>
[RequiresPermission(OperationsPermissions.ManageTasks)]
public sealed record GetTeamBoardQuery : IQuery<TeamBoardDto>;

[RequiresPermission(OperationsPermissions.ReadEmployees)]
public sealed record ListEmployeesQuery : IQuery<IReadOnlyList<EmployeeDto>>;

[RequiresPermission(OperationsPermissions.ReadBranches)]
public sealed record ListBranchesQuery : IQuery<IReadOnlyList<BranchDto>>;

internal sealed class GetTeamBoardHandler(ICurrentUser currentUser, IOperationsQueries queries, TimeProvider time) : IRequestHandler<GetTeamBoardQuery, TeamBoardDto>
{
    private static readonly HashSet<string> FrontLineRoles = new(StringComparer.Ordinal) { PlatformRoles.Teller, PlatformRoles.BranchManager };

    public async Task<TeamBoardDto> Handle(GetTeamBoardQuery query, CancellationToken cancellationToken)
    {
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        IReadOnlyCollection<string>? branches = scope.IsGlobal ? null : scope.BranchCodes.ToArray();
        if (branches is { Count: 0 })
        {
            return new TeamBoardDto([], [], 0, 0);
        }

        var staff = (await queries.ListEmployeesAsync(branches, cancellationToken))
            .Where(e => e.IsActive && FrontLineRoles.Contains(e.Role))
            .ToList();
        var active = await queries.ListActiveTasksForAsync(staff.Select(e => e.Id).ToArray(), cancellationToken);
        var dayStart = new DateTimeOffset(time.GetUtcNow().UtcDateTime.Date, TimeSpan.Zero);
        var completed = await queries.CountCompletedSinceAsync(branches, dayStart, cancellationToken);
        var unassigned = await queries.ListOpenTasksAsync(branches, 100, cancellationToken);

        var members = staff
            .Select(e => new TeamMemberDto(
                e.Id,
                e.FullName,
                e.JobTitle,
                e.Role,
                e.BranchCode,
                active.FirstOrDefault(t => t.AssigneeSubjectId == e.Id && t.Status == "InProgress"),
                active.Count(t => t.AssigneeSubjectId == e.Id),
                completed.GetValueOrDefault(e.Id),
                e.LastActivityAtUtc))
            .OrderBy(m => m.BranchCode, StringComparer.Ordinal)
            .ThenByDescending(m => m.Role == PlatformRoles.BranchManager)
            .ThenBy(m => m.FullName, StringComparer.Ordinal)
            .ToList();

        return new TeamBoardDto(members, unassigned, active.Count(t => t.Status == "InProgress"), completed.Values.Sum());
    }
}

internal sealed class ListEmployeesHandler(ICurrentUser currentUser, IOperationsQueries queries) : IRequestHandler<ListEmployeesQuery, IReadOnlyList<EmployeeDto>>
{
    public async Task<IReadOnlyList<EmployeeDto>> Handle(ListEmployeesQuery query, CancellationToken cancellationToken)
    {
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        if (!scope.IsGlobal && scope.BranchCodes.Count == 0)
        {
            return [];
        }

        var employees = await queries.ListEmployeesAsync(scope.IsGlobal ? null : scope.BranchCodes.ToArray(), cancellationToken);
        var managers = await queries.FindEmployeesAsync(employees.Select(e => e.ManagerSubjectId).OfType<string>().Distinct().ToArray(), cancellationToken);
        return employees.Select(e => ToDto(e, e.ManagerSubjectId is null ? null : managers.GetValueOrDefault(e.ManagerSubjectId))).ToList();
    }

    private static EmployeeDto ToDto(Employee e, Employee? manager) =>
        new(e.Id, e.FullName, e.Email, e.Role, e.JobTitle, e.BranchCode, e.ManagerSubjectId, e.IsActive)
        {
            ManagerName = manager?.FullName,
            ManagerJobTitle = manager?.JobTitle,
        };
}

internal sealed class ListBranchesHandler(IOperationsQueries queries) : IRequestHandler<ListBranchesQuery, IReadOnlyList<BranchDto>>
{
    public async Task<IReadOnlyList<BranchDto>> Handle(ListBranchesQuery query, CancellationToken cancellationToken) =>
        (await queries.ListBranchesAsync(cancellationToken)).Select(b => new BranchDto(b.Id, b.Name, b.City)).ToList();
}
