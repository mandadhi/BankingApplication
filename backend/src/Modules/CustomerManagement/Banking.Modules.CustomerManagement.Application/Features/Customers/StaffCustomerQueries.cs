using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.CustomerManagement.Application.Abstractions;
using Banking.Modules.CustomerManagement.Application.Authorization;
using Banking.Modules.CustomerManagement.Application.DTOs;
using Banking.Modules.CustomerManagement.Domain.Customers;
using FluentValidation;
using MediatR;

namespace Banking.Modules.CustomerManagement.Application.Features.Customers;

/// <summary>Staff customer directory. Customers are bank-wide (not branch-bound), so every staff role sees all of them.</summary>
[RequiresPermission(CustomerPermissions.Read)]
public sealed record ListCustomersQuery(
    string? Search,
    int Page = 1,
    int PageSize = Paging.DefaultPageSize,
    CustomerStatus? Status = null,
    KycStatus? KycStatus = null,
    DateOnly? KycExpiresBy = null,
    DateOnly? RegisteredFrom = null,
    DateOnly? RegisteredTo = null,
    CustomerSort Sort = CustomerSort.Name,
    bool Descending = false) : IQuery<PagedResult<CustomerSummaryDto>>;

/// <summary>One profile: customers their own, staff any.</summary>
[RequiresPermission(CustomerPermissions.View)]
public sealed record GetCustomerByIdQuery(Guid CustomerId) : IQuery<CustomerProfileDto>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => CustomerId.ToString();
}

internal sealed class ListCustomersHandler(ICurrentUser currentUser, CustomerAccess access, ICustomerQueries queries)
    : IRequestHandler<ListCustomersQuery, PagedResult<CustomerSummaryDto>>
{
    public async Task<PagedResult<CustomerSummaryDto>> Handle(ListCustomersQuery q, CancellationToken cancellationToken) =>
        access.MayBrowse(await currentUser.GetAccessScopeAsync(cancellationToken))
            ? await queries.ListAsync(
                new CustomerListCriteria(q.Search?.Trim(), q.Status, q.KycStatus, q.KycExpiresBy, q.RegisteredFrom, q.RegisteredTo, q.Sort, q.Descending, q.Page, q.PageSize),
                cancellationToken)
            : new PagedResult<CustomerSummaryDto>([], q.Page, q.PageSize, 0);
}

internal sealed class GetCustomerByIdHandler(CustomerAccess access, ICustomerQueries queries) : IRequestHandler<GetCustomerByIdQuery, CustomerProfileDto>
{
    public async Task<CustomerProfileDto> Handle(GetCustomerByIdQuery query, CancellationToken cancellationToken)
    {
        await access.RequireVisibleAsync(query.CustomerId, cancellationToken);
        return await queries.GetProfileAsync(query.CustomerId, cancellationToken) ?? throw new NotFoundException("Customer", query.CustomerId);
    }
}

internal sealed class ListCustomersValidator : AbstractValidator<ListCustomersQuery>
{
    public ListCustomersValidator()
    {
        RuleFor(q => q.Page).InclusiveBetween(1, 100_000);
        RuleFor(q => q.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
        RuleFor(q => q.Search).MaximumLength(100);
        RuleFor(q => q.Status).IsInEnum();
        RuleFor(q => q.KycStatus).IsInEnum();
        RuleFor(q => q.Sort).IsInEnum();
        RuleFor(q => q.RegisteredTo).GreaterThanOrEqualTo(q => q.RegisteredFrom).When(q => q.RegisteredFrom is not null && q.RegisteredTo is not null)
            .WithMessage("The end date must not be before the start date.");
    }
}
