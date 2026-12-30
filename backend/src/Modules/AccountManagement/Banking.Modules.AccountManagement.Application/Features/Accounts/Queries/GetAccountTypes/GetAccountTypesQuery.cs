using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Application.Abstractions;
using Banking.Modules.AccountManagement.Application.Authorization;
using Banking.Modules.AccountManagement.Application.DTOs;
using MediatR;

namespace Banking.Modules.AccountManagement.Application.Features.Accounts.Queries.GetAccountTypes;

/// <summary>Account products that can currently be opened (reference data).</summary>
[RequiresPermission(AccountPermissions.Read)]
public sealed record GetAccountTypesQuery : IQuery<IReadOnlyList<AccountTypeDto>>;

internal sealed class GetAccountTypesHandler(IAccountQueries queries) : IRequestHandler<GetAccountTypesQuery, IReadOnlyList<AccountTypeDto>>
{
    public Task<IReadOnlyList<AccountTypeDto>> Handle(GetAccountTypesQuery query, CancellationToken cancellationToken) =>
        queries.ListAccountTypesAsync(cancellationToken);
}
