using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.FundTransfer.Application.Authorization;
using Banking.Modules.FundTransfer.Application.DTOs;
using Banking.Modules.FundTransfer.Application.Services;
using Banking.Modules.TransactionManagement.Contracts.Services;
using FluentValidation;
using MediatR;

namespace Banking.Modules.FundTransfer.Application.Features.Ledger;

/// <summary>Account statement: postings, newest first. Owner, branch staff or bank-wide roles only.</summary>
[RequiresPermission(TransferPermissions.Read)]
public sealed record GetLedgerEntriesQuery(Guid AccountId, int Page = 1, int PageSize = Paging.DefaultPageSize) : IQuery<PagedResult<LedgerEntryDto>>;

internal sealed class GetLedgerEntriesHandler(ICurrentUser currentUser, IAccountModuleApi accounts, ITransactionModuleApi transactions)
    : IRequestHandler<GetLedgerEntriesQuery, PagedResult<LedgerEntryDto>>
{
    public async Task<PagedResult<LedgerEntryDto>> Handle(GetLedgerEntriesQuery query, CancellationToken cancellationToken)
    {
        var account = await accounts.GetAccountStatusAsync(query.AccountId, cancellationToken);
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        if (account is null || !TransferAccess.CanSeeAccount(scope, account.CustomerId, account.BranchCode))
        {
            throw new NotFoundException("Account", query.AccountId);
        }

        var statement = await transactions.ListStatementAsync(query.AccountId, query.Page, query.PageSize, cancellationToken);
        return new PagedResult<LedgerEntryDto>([.. statement.Items.Select(e => e.ToDto())], query.Page, query.PageSize, statement.TotalCount);
    }
}

internal static class LedgerEntryMapping
{
    public static LedgerEntryDto ToDto(this StatementEntry e) =>
        new(e.EntryId, e.AccountId, e.Kind, e.Amount, e.Currency, e.BalanceAfter, e.Description, e.ExternalId, e.PostedAtUtc);
}

internal sealed class GetLedgerEntriesValidator : AbstractValidator<GetLedgerEntriesQuery>
{
    public GetLedgerEntriesValidator()
    {
        RuleFor(q => q.AccountId).NotEmpty();
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
    }
}
