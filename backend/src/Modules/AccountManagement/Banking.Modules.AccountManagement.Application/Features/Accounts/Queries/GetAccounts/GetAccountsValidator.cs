using Banking.BuildingBlocks.Application.Pagination;
using FluentValidation;

namespace Banking.Modules.AccountManagement.Application.Features.Accounts.Queries.GetAccounts;

internal sealed class GetAccountsValidator : AbstractValidator<GetAccountsQuery>
{
    public GetAccountsValidator()
    {
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
        RuleFor(q => q.Status).IsInEnum().When(q => q.Status.HasValue);
        RuleFor(q => q.BranchCode).Matches("^[A-Za-z0-9]{3,10}$").When(q => q.BranchCode is not null);
    }
}
