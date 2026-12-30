using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.TransactionManagement.Application.Abstractions;
using Banking.Modules.TransactionManagement.Application.Authorization;
using Banking.Modules.TransactionManagement.Application.DTOs;
using Banking.Modules.TransactionManagement.Application.Features.History;
using Banking.Modules.TransactionManagement.Domain.Ledger;
using FluentValidation;
using MediatR;

namespace Banking.Modules.TransactionManagement.Application.Features.Summary;

public enum FlowPeriod
{
    Month = 1,
    Quarter = 2,
    Year = 3,
}

/// <summary>Credits and debits in the calendar month, quarter or year that contains a UTC day. Defaults to today.</summary>
[RequiresPermission(TransactionPermissions.Read)]
public sealed record GetMoneyFlowQuery(FlowPeriod Period, DateOnly? On, Guid? AccountId, Guid? CustomerId) : IQuery<MoneyFlowDto>;

internal sealed class GetMoneyFlowHandler(ICurrentUser currentUser, ITransactionQueries queries, TimeProvider time)
    : IRequestHandler<GetMoneyFlowQuery, MoneyFlowDto>
{
    public async Task<MoneyFlowDto> Handle(GetMoneyFlowQuery query, CancellationToken cancellationToken)
    {
        TransactionAccess.RequireSubject(currentUser, query.CustomerId, query.AccountId);
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        var (from, to) = RangeOf(query.Period, query.On ?? DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime));
        var days = await queries.ListDailyFlowAsync(scope.ToFilter(), query.CustomerId, query.AccountId, from, to, cancellationToken);

        return new MoneyFlowDto(
            query.Period.ToString(),
            from,
            to,
            [.. days.GroupBy(d => d.Currency).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => ToCurrency(g.Key, [.. g]))],
            [.. days
                .GroupBy(d => (Start: query.Period == FlowPeriod.Month ? d.Date : new DateOnly(d.Date.Year, d.Date.Month, 1), d.Currency))
                .OrderBy(g => g.Key.Start).ThenBy(g => g.Key.Currency, StringComparer.Ordinal)
                .Select(g => new FlowBucketDto(g.Key.Start, g.Key.Currency, Total(g, EntryDirection.Credit).Amount, Total(g, EntryDirection.Debit).Amount))]);
    }

    internal static (DateOnly From, DateOnly To) RangeOf(FlowPeriod period, DateOnly on)
    {
        var (from, months) = period switch
        {
            FlowPeriod.Year => (new DateOnly(on.Year, 1, 1), 12),
            FlowPeriod.Quarter => (new DateOnly(on.Year, ((on.Month - 1) / 3 * 3) + 1, 1), 3),
            _ => (new DateOnly(on.Year, on.Month, 1), 1),
        };
        return (from, from.AddMonths(months).AddDays(-1));
    }

    private static CurrencyFlowDto ToCurrency(string currency, IReadOnlyList<DailyFlow> days)
    {
        var (credited, debited) = (Total(days, EntryDirection.Credit), Total(days, EntryDirection.Debit));
        return new CurrencyFlowDto(currency, credited, debited, credited.Amount - debited.Amount);
    }

    private static AmountCountDto Total(IEnumerable<DailyFlow> days, EntryDirection direction)
    {
        var matching = days.Where(d => d.Direction == direction).ToList();
        return new AmountCountDto(matching.Sum(d => d.Count), matching.Sum(d => d.Amount));
    }
}

internal sealed class GetMoneyFlowValidator : AbstractValidator<GetMoneyFlowQuery>
{
    public GetMoneyFlowValidator()
    {
        RuleFor(q => q.Period).IsInEnum();
        RuleFor(q => q.On).InclusiveBetween(new DateOnly(2000, 1, 1), new DateOnly(2999, 12, 31));
    }
}
