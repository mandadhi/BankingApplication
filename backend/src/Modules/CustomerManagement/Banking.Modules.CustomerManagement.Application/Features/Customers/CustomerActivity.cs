using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Application.Authorization;
using Banking.Modules.CustomerManagement.Application.DTOs;
using Banking.Modules.CustomerManagement.Domain.Customers;
using Banking.Modules.TransactionManagement.Contracts.Services;
using FluentValidation;
using MediatR;

namespace Banking.Modules.CustomerManagement.Application.Features.Customers;

/// <summary>Accounts the customer holds, alone or jointly, limited to the employee's branches.</summary>
[RequiresPermission(CustomerPermissions.View)]
public sealed record GetCustomerAccountsQuery(Guid CustomerId) : IQuery<IReadOnlyList<CustomerAccountDto>>;

/// <summary>
/// Latest entries on the accounts the customer is the primary holder of. Joint holdings are left out because
/// Transaction Management gives joint holders no access to the account's transactions.
/// </summary>
[RequiresPermission(CustomerPermissions.View)]
public sealed record GetCustomerTransactionsQuery(Guid CustomerId, int Take = 10) : IQuery<IReadOnlyList<CustomerTransactionDto>>;

[RequiresPermission(CustomerPermissions.ReadAudit)]
public sealed record GetCustomerAuditHistoryQuery(Guid CustomerId, int Page = 1, int PageSize = Paging.DefaultPageSize) : IQuery<PagedResult<CustomerAuditDto>>;

internal sealed class CustomerActivityHandler(
    CustomerAccess access, IAccountModuleApi accounts, ITransactionModuleApi transactions, ICustomerRelationshipRepository relationships, ICustomerQueries queries)
    : IRequestHandler<GetCustomerAccountsQuery, IReadOnlyList<CustomerAccountDto>>,
      IRequestHandler<GetCustomerTransactionsQuery, IReadOnlyList<CustomerTransactionDto>>,
      IRequestHandler<GetCustomerAuditHistoryQuery, PagedResult<CustomerAuditDto>>
{
    public async Task<IReadOnlyList<CustomerAccountDto>> Handle(GetCustomerAccountsQuery query, CancellationToken cancellationToken)
    {
        var result = (await OwnAccountsAsync(query.CustomerId, cancellationToken)).Select(a => ToDto(a, HolderRole.Primary)).ToList();
        var scope = await access.GetScopeAsync(cancellationToken);
        foreach (var holding in (await relationships.ListAsync(query.CustomerId, [], cancellationToken)).Where(r => r.EndedAtUtc is null))
        {
            if (await accounts.GetAccountStatusAsync(holding.AccountId, cancellationToken) is { } account && scope.MaySee(query.CustomerId, account))
            {
                result.Add(ToDto(account, HolderRole.Secondary));
            }
        }

        return result;
    }

    public async Task<IReadOnlyList<CustomerTransactionDto>> Handle(GetCustomerTransactionsQuery query, CancellationToken cancellationToken)
    {
        var entries = new List<CustomerTransactionDto>();
        foreach (var account in await OwnAccountsAsync(query.CustomerId, cancellationToken))
        {
            var page = await transactions.ListStatementAsync(account.AccountId, 1, query.Take, cancellationToken);
            entries.AddRange(page.Items.Select(e => new CustomerTransactionDto(
                e.EntryId, e.AccountId, account.MaskedAccountNumber, e.Kind, e.Amount, e.Currency, e.Description, e.PostedAtUtc)));
        }

        return [.. entries.OrderByDescending(e => e.PostedAtUtc).ThenByDescending(e => e.EntryId).Take(query.Take)];
    }

    public async Task<PagedResult<CustomerAuditDto>> Handle(GetCustomerAuditHistoryQuery query, CancellationToken cancellationToken)
    {
        await access.RequireServedAsync(query.CustomerId, cancellationToken);
        return await queries.ListAuditAsync(query.CustomerId, query.Page, query.PageSize, cancellationToken);
    }

    private async Task<IEnumerable<AccountStatusSnapshot>> OwnAccountsAsync(Guid customerId, CancellationToken cancellationToken)
    {
        await access.RequireVisibleAsync(customerId, cancellationToken);
        var scope = await access.GetScopeAsync(cancellationToken);
        return (await accounts.ListCustomerAccountsAsync(customerId, cancellationToken)).Where(a => scope.MaySee(customerId, a));
    }

    private static CustomerAccountDto ToDto(AccountStatusSnapshot a, HolderRole role) =>
        new(a.AccountId, a.MaskedAccountNumber, a.AccountTypeCode, a.Currency, a.BranchCode, a.Status, role.ToString());
}

internal static class AccountScope
{
    /// <summary>Looking at one's own record, or at an account of a branch the employee serves.</summary>
    public static bool MaySee(this UserAccessScope scope, Guid customerId, AccountStatusSnapshot account) =>
        scope.CustomerId == customerId || scope.CanAccessBranch(account.BranchCode);
}

internal sealed class GetCustomerTransactionsValidator : AbstractValidator<GetCustomerTransactionsQuery>
{
    public GetCustomerTransactionsValidator() => RuleFor(q => q.Take).InclusiveBetween(1, 50);
}

internal sealed class GetCustomerAuditHistoryValidator : AbstractValidator<GetCustomerAuditHistoryQuery>
{
    public GetCustomerAuditHistoryValidator()
    {
        RuleFor(q => q.Page).InclusiveBetween(1, 100_000);
        RuleFor(q => q.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
    }
}
