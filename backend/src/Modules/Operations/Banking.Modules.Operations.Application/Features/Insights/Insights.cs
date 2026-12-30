using System.Globalization;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.CustomerManagement.Contracts.Services;
using Banking.Modules.FundTransfer.Contracts.Services;
using Banking.Modules.Operations.Application.Abstractions;
using Banking.Modules.Operations.Application.Authorization;
using Banking.Modules.Operations.Application.DTOs;
using Banking.Modules.Operations.Domain;
using Banking.Modules.Operations.Domain.Workforce;
using FluentValidation;
using MediatR;

namespace Banking.Modules.Operations.Application.Features.Insights;

/// <summary>Bank-wide dashboard for the administrator: customers, staff, accounts, transfers, tasks and branch targets.</summary>
[RequiresPermission(OperationsPermissions.ReadInsights)]
public sealed record GetInsightsOverviewQuery : IQuery<InsightsOverviewDto>;

/// <summary>Current-month performance against targets, per branch in the caller's scope.</summary>
[RequiresPermission(OperationsPermissions.ReadBranchInsights)]
public sealed record GetBranchPerformanceQuery(string? Month) : IQuery<IReadOnlyList<BranchPerformanceDto>>;

[RequiresPermission(OperationsPermissions.ManageTargets)]
public sealed record GetTargetsQuery(string Month) : IQuery<IReadOnlyList<BranchTargetDto>>;

[RequiresPermission(OperationsPermissions.ManageTargets)]
public sealed record SetTargetCommand(string BranchCode, string Month, int NewAccountsTarget, int TransactionsTarget) : ICommand<BranchTargetDto>;

/// <summary>Shared calculations: the reporting month and branch performance assembled from every module's figures.</summary>
internal sealed class PerformanceCalculator(
    IOperationsQueries queries,
    IAccountModuleApi accounts,
    IFundTransferModuleApi transfers,
    TimeProvider time)
{
    public DateTimeOffset Now => time.GetUtcNow();

    public DateTimeOffset MonthStart => new(Now.Year, Now.Month, 1, 0, 0, 0, TimeSpan.Zero);

    public DateTimeOffset DayStart => new(Now.UtcDateTime.Date, TimeSpan.Zero);

    public string Month => MonthStart.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    public async Task<IReadOnlyList<BranchPerformanceDto>> BranchesAsync(
        IReadOnlyCollection<string>? branchFilter,
        AccountStatistics accountStats,
        TransferStatistics transferStats,
        CancellationToken cancellationToken)
    {
        var branches = await queries.ListBranchesAsync(cancellationToken);
        var targets = (await queries.ListTargetsAsync(Month, cancellationToken)).ToDictionary(t => t.BranchCode, StringComparer.Ordinal);
        var employees = await queries.ListEmployeesAsync(null, cancellationToken);
        var openTasks = await queries.CountOpenTasksByBranchAsync(cancellationToken);
        return branches
            .Where(b => branchFilter is null || branchFilter.Contains(b.Id))
            .Select(b => new BranchPerformanceDto(
                b.Id,
                b.Name,
                Month,
                accountStats.OpenedSinceByBranch.GetValueOrDefault(b.Id),
                targets.GetValueOrDefault(b.Id)?.NewAccountsTarget ?? 0,
                transferStats.TransactionsThisMonthByBranch.GetValueOrDefault(b.Id),
                targets.GetValueOrDefault(b.Id)?.TransactionsTarget ?? 0,
                employees.Count(e => e.IsActive && e.BranchCode == b.Id),
                openTasks.GetValueOrDefault(b.Id)))
            .ToList();
    }

    public Task<AccountStatistics> AccountStatsAsync(CancellationToken cancellationToken) => accounts.GetStatisticsAsync(MonthStart, cancellationToken);

    public Task<TransferStatistics> TransferStatsAsync(CancellationToken cancellationToken) => transfers.GetStatisticsAsync(MonthStart, DayStart, cancellationToken);
}

internal sealed class GetInsightsOverviewHandler(PerformanceCalculator calc, IOperationsQueries queries, ICustomerModuleApi customers)
    : IRequestHandler<GetInsightsOverviewQuery, InsightsOverviewDto>
{
    public async Task<InsightsOverviewDto> Handle(GetInsightsOverviewQuery query, CancellationToken cancellationToken)
    {
        var customerStats = await customers.GetStatisticsAsync(calc.MonthStart, cancellationToken);
        var accountStats = await calc.AccountStatsAsync(cancellationToken);
        var transferStats = await calc.TransferStatsAsync(cancellationToken);
        var employees = (await queries.ListEmployeesAsync(null, cancellationToken)).Where(e => e.IsActive).ToList();
        var tasks = await queries.GetTaskCountsAsync(calc.DayStart, calc.MonthStart, cancellationToken);

        return new InsightsOverviewDto(
            calc.Now,
            calc.Month,
            new CustomerInsightsDto(customerStats.Total, customerStats.NewSince, customerStats.Verified),
            new EmployeeInsightsDto(employees.Count, employees.GroupBy(e => e.Role, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal)),
            new AccountInsightsDto(accountStats.Total, accountStats.ByStatus, accountStats.OpenedSince, accountStats.PendingApproval),
            new TransferInsightsDto(
                transferStats.Today,
                transferStats.ThisMonth,
                transferStats.PendingReview,
                transferStats.FailedOrReturned,
                transferStats.ByType,
                transferStats.VolumeThisMonth.Select(v => new CurrencyAmountDto(v.Currency, v.Amount)).ToList()),
            new TaskInsightsDto(tasks.Open, tasks.InProgress, tasks.CompletedToday, tasks.AverageCompletionMinutes),
            await calc.BranchesAsync(null, accountStats, transferStats, cancellationToken));
    }
}

internal sealed class GetBranchPerformanceHandler(ICurrentUser currentUser, PerformanceCalculator calc)
    : IRequestHandler<GetBranchPerformanceQuery, IReadOnlyList<BranchPerformanceDto>>
{
    public async Task<IReadOnlyList<BranchPerformanceDto>> Handle(GetBranchPerformanceQuery query, CancellationToken cancellationToken)
    {
        if (query.Month is not null && query.Month != calc.Month)
        {
            throw new DomainException(OperationsErrors.InvalidTarget, "Performance is available for the current month only.");
        }

        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        if (!scope.IsGlobal && scope.BranchCodes.Count == 0)
        {
            return [];
        }

        var accountStats = await calc.AccountStatsAsync(cancellationToken);
        var transferStats = await calc.TransferStatsAsync(cancellationToken);
        return await calc.BranchesAsync(scope.IsGlobal ? null : scope.BranchCodes, accountStats, transferStats, cancellationToken);
    }
}

internal sealed class GetTargetsHandler(IOperationsQueries queries) : IRequestHandler<GetTargetsQuery, IReadOnlyList<BranchTargetDto>>
{
    public async Task<IReadOnlyList<BranchTargetDto>> Handle(GetTargetsQuery query, CancellationToken cancellationToken)
    {
        var branches = await queries.ListBranchesAsync(cancellationToken);
        var targets = (await queries.ListTargetsAsync(query.Month, cancellationToken)).ToDictionary(t => t.BranchCode, StringComparer.Ordinal);

        // Every branch appears, with zero targets when none were set yet.
        return branches
            .Select(b => targets.TryGetValue(b.Id, out var t)
                ? new BranchTargetDto(b.Id, query.Month, t.NewAccountsTarget, t.TransactionsTarget)
                : new BranchTargetDto(b.Id, query.Month, 0, 0))
            .ToList();
    }
}

internal sealed class SetTargetHandler(
    ICurrentUser currentUser,
    IOperationsQueries queries,
    IBranchTargetRepository targets,
    IOperationsUnitOfWork unitOfWork,
    TimeProvider time) : IRequestHandler<SetTargetCommand, BranchTargetDto>
{
    public async Task<BranchTargetDto> Handle(SetTargetCommand command, CancellationToken cancellationToken)
    {
        var branch = command.BranchCode.ToUpperInvariant();
        if ((await queries.ListBranchesAsync(cancellationToken)).All(b => b.Id != branch))
        {
            throw new DomainException(OperationsErrors.InvalidTarget, $"Branch '{branch}' does not exist.");
        }

        var target = await targets.GetAsync(branch, command.Month, cancellationToken);
        if (target is null)
        {
            targets.Add(new BranchTarget(branch, command.Month, command.NewAccountsTarget, command.TransactionsTarget, currentUser.SubjectId!, time.GetUtcNow()));
        }
        else
        {
            target.Set(command.NewAccountsTarget, command.TransactionsTarget, currentUser.SubjectId!, time.GetUtcNow());
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new BranchTargetDto(branch, command.Month, command.NewAccountsTarget, command.TransactionsTarget);
    }
}

internal static class MonthRule
{
    public static bool IsValid(string? month) =>
        month is not null && DateTime.TryParseExact(month, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
}

internal sealed class GetTargetsValidator : AbstractValidator<GetTargetsQuery>
{
    public GetTargetsValidator() => RuleFor(q => q.Month).Must(MonthRule.IsValid).WithMessage("Month must be in yyyy-MM format.");
}

internal sealed class GetBranchPerformanceValidator : AbstractValidator<GetBranchPerformanceQuery>
{
    public GetBranchPerformanceValidator() =>
        RuleFor(q => q.Month).Must(MonthRule.IsValid).When(q => q.Month is not null).WithMessage("Month must be in yyyy-MM format.");
}

internal sealed class SetTargetValidator : AbstractValidator<SetTargetCommand>
{
    public SetTargetValidator()
    {
        RuleFor(c => c.BranchCode).NotEmpty().Matches("^[A-Za-z0-9]{3,10}$");
        RuleFor(c => c.Month).Must(MonthRule.IsValid).WithMessage("Month must be in yyyy-MM format.");
        RuleFor(c => c.NewAccountsTarget).InclusiveBetween(0, 100_000);
        RuleFor(c => c.TransactionsTarget).InclusiveBetween(0, 10_000_000);
    }
}
