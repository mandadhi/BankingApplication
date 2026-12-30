using Banking.BuildingBlocks.Application.Pagination;
using Banking.Modules.AccountManagement.Application.Abstractions;
using Banking.Modules.AccountManagement.Application.Authorization;
using Banking.Modules.AccountManagement.Application.DTOs;
using MediatR;

namespace Banking.Modules.AccountManagement.Application.Features.Accounts.Queries.GetAccounts;

internal sealed class GetAccountsHandler(IAccountQueries queries, AccountAccessPolicy accessPolicy)
    : IRequestHandler<GetAccountsQuery, PagedResult<AccountSummaryDto>>
{
    public async Task<PagedResult<AccountSummaryDto>> Handle(GetAccountsQuery query, CancellationToken cancellationToken)
    {
        var scope = await accessPolicy.GetScopeAsync(cancellationToken);
        if (!scope.IsGlobal && scope.CustomerId is null && scope.BranchCodes.Count == 0)
        {
            return new PagedResult<AccountSummaryDto>([], query.Page, query.PageSize, 0);
        }

        var criteria = new AccountListCriteria(
            scope.IsGlobal,
            scope.CustomerId,
            scope.BranchCodes.ToArray(),
            query.Status,
            query.BranchCode?.ToUpperInvariant(),
            query.CustomerId,
            query.Page,
            query.PageSize);
        return await queries.ListAsync(criteria, cancellationToken);
    }
}
