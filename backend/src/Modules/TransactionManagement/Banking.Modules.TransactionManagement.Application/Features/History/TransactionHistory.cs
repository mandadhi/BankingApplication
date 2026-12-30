using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.TransactionManagement.Application.Abstractions;
using Banking.Modules.TransactionManagement.Application.Authorization;
using Banking.Modules.TransactionManagement.Application.DTOs;
using Banking.Modules.TransactionManagement.Domain.Ledger;
using Banking.Modules.TransactionManagement.Domain.Transactions;
using FluentValidation;
using MediatR;

namespace Banking.Modules.TransactionManagement.Application.Features.History;

/// <summary>Transactions in the caller's scope: customers see their own, staff their branches, bank-wide roles all.</summary>
/// <remarks>
/// Reference: Matches any part of the reference.
/// From: First UTC day, inclusive.
/// To: Last UTC day, inclusive.
/// </remarks>
[RequiresPermission(TransactionPermissions.Read)]
public sealed record ListTransactionsQuery(
    TransactionType? Type,
    TransactionStatus? Status,
    Guid? AccountId,
    string? Reference,
    DateOnly? From,
    DateOnly? To,
    TransactionSort Sort = TransactionSort.Date,
    bool Descending = true,
    int Page = 1,
    int PageSize = Paging.DefaultPageSize,
    Guid? CustomerId = null) : IQuery<PagedResult<TransactionDto>>;

/// <summary>Same as <see cref="ListTransactionsQuery"/> for one account, which must be visible to the caller.</summary>
[RequiresPermission(TransactionPermissions.Read)]
public sealed record ListAccountTransactionsQuery(Guid AccountId, int Page = 1, int PageSize = Paging.DefaultPageSize) : IQuery<PagedResult<TransactionDto>>;

[RequiresPermission(TransactionPermissions.Read)]
public sealed record GetTransactionQuery(Guid TransactionId) : IQuery<TransactionDetailsDto>;

[RequiresPermission(TransactionPermissions.Read)]
public sealed record GetTransactionByReferenceQuery(string Reference) : IQuery<TransactionDetailsDto>;

internal sealed class ListTransactionsHandler(ICurrentUser currentUser, ITransactionQueries queries) : IRequestHandler<ListTransactionsQuery, PagedResult<TransactionDto>>
{
    public async Task<PagedResult<TransactionDto>> Handle(ListTransactionsQuery q, CancellationToken cancellationToken)
    {
        TransactionAccess.RequireSubject(currentUser, q.CustomerId, q.AccountId);
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        var page = await queries.ListAsync(
            new TransactionListCriteria(scope.ToFilter(), q.Type, q.Status, q.AccountId, q.Reference?.Trim().ToUpperInvariant(), q.From, q.To, q.Sort, q.Descending, q.Page, q.PageSize, q.CustomerId),
            cancellationToken);
        return page.ToDtos(scope);
    }
}

internal sealed class ListAccountTransactionsHandler(ICurrentUser currentUser, IAccountModuleApi accounts, ITransactionQueries queries)
    : IRequestHandler<ListAccountTransactionsQuery, PagedResult<TransactionDto>>
{
    public async Task<PagedResult<TransactionDto>> Handle(ListAccountTransactionsQuery q, CancellationToken cancellationToken)
    {
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        await TransactionAccess.RequireAsync(
            accounts, q.AccountId, a => TransactionAccess.Owns(scope, a) || TransactionAccess.CanServe(scope, a), cancellationToken);
        var page = await queries.ListAsync(
            new TransactionListCriteria(scope.ToFilter(), null, null, q.AccountId, null, null, null, TransactionSort.Date, true, q.Page, q.PageSize), cancellationToken);
        return page.ToDtos(scope);
    }
}

internal sealed class GetTransactionHandler(ICurrentUser currentUser, ITransactionQueries queries)
    : IRequestHandler<GetTransactionQuery, TransactionDetailsDto>, IRequestHandler<GetTransactionByReferenceQuery, TransactionDetailsDto>
{
    public async Task<TransactionDetailsDto> Handle(GetTransactionQuery query, CancellationToken cancellationToken) =>
        await PresentAsync(await queries.GetAsync(query.TransactionId, cancellationToken), query.TransactionId, cancellationToken);

    public async Task<TransactionDetailsDto> Handle(GetTransactionByReferenceQuery query, CancellationToken cancellationToken) =>
        await PresentAsync(await queries.GetByReferenceAsync(query.Reference.Trim().ToUpperInvariant(), cancellationToken), query.Reference, cancellationToken);

    private async Task<TransactionDetailsDto> PresentAsync(TransactionRecord? record, object key, CancellationToken cancellationToken)
    {
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        if (record is null || !TransactionAccess.CanSee(scope, record.Transaction))
        {
            throw new NotFoundException("Transaction", key);
        }

        var t = record.Transaction;
        return new TransactionDetailsDto(
            TransactionDto.From(t, scope),
            currentUser.HasPermission(TransactionPermissions.ReadLedger) ? Entries(t) : null,
            record.Reversal is { } r
                ? new TransactionReversalDto(
                    r.OriginalTransactionId, r.OriginalReference, r.ReversalTransactionId, r.ReversalReference, r.Reason, scope.CustomerId is null ? r.ReversedBy : null, r.ReversedAtUtc)
                : null,
            currentUser.HasPermission(TransactionPermissions.ReadAudit)
                ? [.. record.AuditTrail.Select(a => new TransactionAuditDto(a.Action.ToString(), a.Actor, a.Details, a.CorrelationId, a.OccurredAtUtc))]
                : null,
            CanReverse(scope, t));
    }

    private static List<TransactionLedgerEntryDto> Entries(FinancialTransaction t) =>
        [.. t.Entries.OrderBy(e => e.LineNumber).Select(e => new TransactionLedgerEntryDto(
            e.Id, e.LineNumber, AccountLabel(t, e.LedgerAccountId), e.Direction.ToString(), e.Amount, e.Currency, e.BalanceAfter, e.Description, e.PostedAtUtc))];

    private static string AccountLabel(FinancialTransaction t, Guid ledgerAccountId) =>
        ledgerAccountId == t.SourceAccountId ? t.SourceAccountMasked!
        : ledgerAccountId == t.DestinationAccountId ? t.DestinationAccountMasked!
        : InternalLedgerAccounts.All.FirstOrDefault(a => a.Id == ledgerAccountId)?.Code ?? "Unknown";

    private bool CanReverse(UserAccessScope scope, FinancialTransaction t)
    {
        if (!currentUser.HasPermission(TransactionPermissions.Reverse) || !TransactionAccess.CanServe(scope, t))
        {
            return false;
        }

        try
        {
            t.EnsureReversibleBy(currentUser.SubjectId!);
            return true;
        }
        catch (DomainException)
        {
            return false;
        }
    }
}

internal static class HistoryMapping
{
    public static TransactionScope ToFilter(this UserAccessScope scope) => new(scope.IsGlobal, scope.CustomerId, [.. scope.BranchCodes]);

    public static PagedResult<TransactionDto> ToDtos(this PagedResult<FinancialTransaction> page, UserAccessScope scope) =>
        new([.. page.Items.Select(t => TransactionDto.From(t, scope))], page.Page, page.PageSize, page.TotalCount);
}

internal sealed class ListTransactionsValidator : AbstractValidator<ListTransactionsQuery>
{
    public ListTransactionsValidator()
    {
        RuleFor(q => q.Type).IsInEnum();
        RuleFor(q => q.Status).IsInEnum();
        RuleFor(q => q.Sort).IsInEnum();
        RuleFor(q => q.Reference).MaximumLength(24);
        RuleFor(q => q.To).GreaterThanOrEqualTo(q => q.From).When(q => q.From is not null && q.To is not null).WithMessage("The end date must not be before the start date.");
        RuleFor(q => q.Page).InclusiveBetween(1, 100_000);
        RuleFor(q => q.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
    }
}

internal sealed class ListAccountTransactionsValidator : AbstractValidator<ListAccountTransactionsQuery>
{
    public ListAccountTransactionsValidator()
    {
        RuleFor(q => q.AccountId).NotEmpty();
        RuleFor(q => q.Page).InclusiveBetween(1, 100_000);
        RuleFor(q => q.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
    }
}
