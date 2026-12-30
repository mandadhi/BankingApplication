using Banking.BuildingBlocks.Application.Auditing;

namespace Banking.Modules.Operations.Application.DTOs;

public sealed record BranchDto(string Code, string Name, string City);

public sealed record WorkTaskDto(
    Guid TaskId,
    string Type,
    string Title,
    string? Description,
    string BranchCode,
    string Priority,
    string Status,
    Guid? RelatedResourceId,
    string? AssigneeSubjectId,
    string? AssigneeName,
    string CreatedBy,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? AssignedAtUtc,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? CompletedBy,
    string? CompletionNote,
    DateTimeOffset? DueAtUtc) : IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => TaskId.ToString();
}

public sealed record MyWorkDto(WorkTaskDto? Current, IReadOnlyList<WorkTaskDto> Assigned, IReadOnlyList<WorkTaskDto> Available, int CompletedToday);

public sealed record TeamMemberDto(
    string SubjectId,
    string FullName,
    string JobTitle,
    string Role,
    string? BranchCode,
    WorkTaskDto? CurrentTask,
    int AssignedCount,
    int CompletedToday,
    DateTimeOffset? LastActivityAtUtc);

public sealed record TeamBoardDto(IReadOnlyList<TeamMemberDto> Members, IReadOnlyList<WorkTaskDto> Unassigned, int InProgressCount, int CompletedToday);

public sealed record EmployeeDto(string SubjectId, string FullName, string Email, string Role, string JobTitle, string? BranchCode, string? ManagerSubjectId, bool IsActive)
{
    /// <summary>Set even when the manager works outside the caller's branches, so the reporting line is always readable.</summary>
    public string? ManagerName { get; init; }

    public string? ManagerJobTitle { get; init; }
}

public sealed record BranchTargetDto(string BranchCode, string Month, int NewAccountsTarget, int TransactionsTarget) : IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => $"{BranchCode}:{Month}";
}

public sealed record BranchPerformanceDto(
    string BranchCode,
    string BranchName,
    string Month,
    int NewAccounts,
    int NewAccountsTarget,
    int Transactions,
    int TransactionsTarget,
    int Employees,
    int OpenTasks);

public sealed record CustomerInsightsDto(int Total, int NewThisMonth, int Verified);

public sealed record EmployeeInsightsDto(int Total, IReadOnlyDictionary<string, int> ByRole);

public sealed record AccountInsightsDto(int Total, IReadOnlyDictionary<string, int> ByStatus, int OpenedThisMonth, int PendingApproval);

public sealed record CurrencyAmountDto(string Currency, decimal Amount);

public sealed record TransferInsightsDto(
    int Today,
    int ThisMonth,
    int PendingReview,
    int FailedOrReturned,
    IReadOnlyDictionary<string, int> ByType,
    IReadOnlyList<CurrencyAmountDto> VolumeThisMonth);

public sealed record TaskInsightsDto(int Open, int InProgress, int CompletedToday, double? AverageCompletionMinutes);

public sealed record InsightsOverviewDto(
    DateTimeOffset AsOfUtc,
    string Month,
    CustomerInsightsDto Customers,
    EmployeeInsightsDto Employees,
    AccountInsightsDto Accounts,
    TransferInsightsDto Transfers,
    TaskInsightsDto Tasks,
    IReadOnlyList<BranchPerformanceDto> Branches);
