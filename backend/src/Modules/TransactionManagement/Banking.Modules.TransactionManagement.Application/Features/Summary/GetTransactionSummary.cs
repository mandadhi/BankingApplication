using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.TransactionManagement.Application.Abstractions;
using Banking.Modules.TransactionManagement.Application.Authorization;
using Banking.Modules.TransactionManagement.Application.DTOs;
using Banking.Modules.TransactionManagement.Application.Features.History;
using FluentValidation;
using MediatR;

namespace Banking.Modules.TransactionManagement.Application.Features.Summary;

/// <summary>Totals per currency and per UTC day for the transactions the caller may see. Defaults to the last 30 days.</summary>
[RequiresPermission(TransactionPermissions.Read)]
public sealed record GetTransactionSummaryQuery(DateOnly? From, DateOnly? To, Guid? AccountId, Guid? CustomerId = null) : IQuery<TransactionSummaryDto>;

internal sealed class GetTransactionSummaryHandler(ICurrentUser currentUser, ITransactionQueries queries, TimeProvider time)
    : IRequestHandler<GetTransactionSummaryQuery, TransactionSummaryDto>
{
    public async Task<TransactionSummaryDto> Handle(GetTransactionSummaryQuery query, CancellationToken cancellationToken)
    {
        TransactionAccess.RequireSubject(currentUser, query.CustomerId, query.AccountId);
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        var to = query.To ?? DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var from = query.From ?? to.AddDays(-29);
        return await queries.SummarizeAsync(scope.ToFilter(), query.CustomerId, query.AccountId, from, to, cancellationToken);
    }
}

internal sealed class GetTransactionSummaryValidator : AbstractValidator<GetTransactionSummaryQuery>
{
    public const int MaxDays = 366;

    public GetTransactionSummaryValidator()
    {
        RuleFor(q => q.From)
            .Must((q, from) => from is null || q.To is null || (from <= q.To && q.To.Value.DayNumber - from.Value.DayNumber < MaxDays))
            .WithMessage($"Choose a period of at most {MaxDays} days, ending on or after its start.");
        RuleFor(q => q.From).NotNull().When(q => q.To is not null).WithMessage("Choose both dates, or neither.");
        RuleFor(q => q.To).NotNull().When(q => q.From is not null).WithMessage("Choose both dates, or neither.");
    }
}
