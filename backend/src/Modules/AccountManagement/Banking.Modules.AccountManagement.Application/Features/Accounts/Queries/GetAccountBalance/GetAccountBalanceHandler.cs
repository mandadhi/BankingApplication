using Banking.BuildingBlocks.Application.Exceptions;
using Banking.Modules.AccountManagement.Application.Abstractions;
using Banking.Modules.AccountManagement.Application.Authorization;
using Banking.Modules.AccountManagement.Application.DTOs;
using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.Common;
using MediatR;

namespace Banking.Modules.AccountManagement.Application.Features.Accounts.Queries.GetAccountBalance;

internal sealed class GetAccountBalanceHandler(IAccountQueries queries, AccountAccessPolicy accessPolicy, IAccountBalanceProvider balances)
    : IRequestHandler<GetAccountBalanceQuery, AccountBalanceDto>
{
    public async Task<AccountBalanceDto> Handle(GetAccountBalanceQuery query, CancellationToken cancellationToken)
    {
        var account = await queries.GetByIdAsync(query.AccountId, cancellationToken);
        if (account is null || !await accessPolicy.CanAccessAsync(account.CustomerId, account.BranchCode, cancellationToken))
        {
            throw new NotFoundException("Account", query.AccountId);
        }

        var balance = await balances.GetBalanceAsync(new AccountId(account.AccountId), Currency.From(account.Currency), cancellationToken);
        return new AccountBalanceDto(
            account.AccountId,
            balance.LedgerBalance.Amount,
            balance.AvailableBalance.Amount,
            balance.LedgerBalance.Currency.Code,
            balance.AsOfUtc,
            balance.Source);
    }
}
