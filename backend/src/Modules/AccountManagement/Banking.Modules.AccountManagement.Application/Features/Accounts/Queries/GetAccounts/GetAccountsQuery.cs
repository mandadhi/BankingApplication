using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Application.Authorization;
using Banking.Modules.AccountManagement.Application.DTOs;
using Banking.Modules.AccountManagement.Domain.Accounts;

namespace Banking.Modules.AccountManagement.Application.Features.Accounts.Queries.GetAccounts;

/// <summary>Lists accounts within the caller's scope. Filters narrow the scope; they can never widen it.</summary>
[RequiresPermission(AccountPermissions.Read)]
public sealed record GetAccountsQuery(
    AccountStatus? Status,
    string? BranchCode,
    Guid? CustomerId,
    int Page = 1,
    int PageSize = Paging.DefaultPageSize) : IQuery<PagedResult<AccountSummaryDto>>;
