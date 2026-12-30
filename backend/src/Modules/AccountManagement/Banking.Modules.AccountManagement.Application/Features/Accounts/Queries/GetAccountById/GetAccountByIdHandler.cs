using Banking.BuildingBlocks.Application.Exceptions;
using Banking.Modules.AccountManagement.Application.Abstractions;
using Banking.Modules.AccountManagement.Application.Authorization;
using Banking.Modules.AccountManagement.Application.DTOs;
using MediatR;

namespace Banking.Modules.AccountManagement.Application.Features.Accounts.Queries.GetAccountById;

internal sealed class GetAccountByIdHandler(IAccountQueries queries, AccountAccessPolicy accessPolicy)
    : IRequestHandler<GetAccountByIdQuery, AccountDetailsDto>
{
    public async Task<AccountDetailsDto> Handle(GetAccountByIdQuery query, CancellationToken cancellationToken)
    {
        var account = await queries.GetByIdAsync(query.AccountId, cancellationToken);

        // Out-of-scope accounts are reported as not found so callers cannot probe for account existence.
        if (account is null || !await accessPolicy.CanAccessAsync(account.CustomerId, account.BranchCode, cancellationToken))
        {
            throw new NotFoundException("Account", query.AccountId);
        }

        return account;
    }
}
