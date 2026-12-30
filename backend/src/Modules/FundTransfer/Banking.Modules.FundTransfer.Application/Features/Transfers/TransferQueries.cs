using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Application.Pagination;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Contracts.Services;
using Banking.Modules.CustomerManagement.Contracts.Services;
using Banking.Modules.FundTransfer.Application.Abstractions;
using Banking.Modules.FundTransfer.Application.Authorization;
using Banking.Modules.FundTransfer.Application.DTOs;
using Banking.Modules.FundTransfer.Application.Services;
using Banking.Modules.FundTransfer.Domain.Transfers;
using FluentValidation;
using MediatR;

namespace Banking.Modules.FundTransfer.Application.Features.Transfers;

/// <summary>Transfers in the caller's scope: customers see what they sent and received, staff their branches.</summary>
[RequiresPermission(TransferPermissions.Read)]
public sealed record ListTransfersQuery(
    TransferStatus? Status,
    TransferType? Type,
    Guid? AccountId,
    int Page = 1,
    int PageSize = Paging.DefaultPageSize) : IQuery<PagedResult<TransferDto>>;

[RequiresPermission(TransferPermissions.Read)]
public sealed record GetTransferQuery(Guid TransferId) : IQuery<TransferDto>, IAuditableRequest
{
    string? IAuditableRequest.AuditResourceId => TransferId.ToString();
}

[RequiresPermission(TransferPermissions.Read)]
public sealed record GetPartnerBanksQuery : IQuery<IReadOnlyList<PartnerBankDto>>;

/// <summary>Confirms who an internal transfer would reach before the customer sends it. Shows a masked name only.</summary>
[RequiresPermission(TransferPermissions.Initiate)]
public sealed record LookupBeneficiaryQuery(string AccountNumber) : IQuery<BeneficiaryLookupDto>;

internal sealed class ListTransfersHandler(ICurrentUser currentUser, ITransferQueries queries) : IRequestHandler<ListTransfersQuery, PagedResult<TransferDto>>
{
    public async Task<PagedResult<TransferDto>> Handle(ListTransfersQuery query, CancellationToken cancellationToken)
    {
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        var isReviewQueue = query.Status == TransferStatus.PendingReview && currentUser.HasPermission(TransferPermissions.Review);
        if (query.AccountId is null && scope.CustomerId is null && !isReviewQueue && !currentUser.HasPermission(TransferPermissions.Browse))
        {
            throw new ValidationException([new(nameof(query.AccountId), "Open a customer's account to see its transfers.")]);
        }

        if (!scope.IsGlobal && scope.CustomerId is null && scope.BranchCodes.Count == 0)
        {
            return new PagedResult<TransferDto>([], query.Page, query.PageSize, 0);
        }

        return await queries.ListAsync(
            new TransferListCriteria(scope.IsGlobal, scope.CustomerId, scope.BranchCodes.ToArray(), query.Status?.ToString(), query.Type?.ToString(), query.AccountId, query.Page, query.PageSize),
            cancellationToken);
    }
}

internal sealed class GetTransferHandler(ICurrentUser currentUser, ITransferQueries queries) : IRequestHandler<GetTransferQuery, TransferDto>
{
    public async Task<TransferDto> Handle(GetTransferQuery query, CancellationToken cancellationToken)
    {
        var found = await queries.GetAsync(query.TransferId, cancellationToken);
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        if (found is not { } result || !TransferAccess.CanSeeTransfer(scope, result.Visibility))
        {
            throw new NotFoundException("Transfer", query.TransferId);
        }

        return result.Transfer;
    }
}

internal sealed class GetPartnerBanksHandler(IPartnerBankRepository banks) : IRequestHandler<GetPartnerBanksQuery, IReadOnlyList<PartnerBankDto>>
{
    public async Task<IReadOnlyList<PartnerBankDto>> Handle(GetPartnerBanksQuery query, CancellationToken cancellationToken) =>
        (await banks.ListAsync(enabledOnly: true, cancellationToken)).Select(b => new PartnerBankDto(b.Code, b.Name)).ToList();
}

internal sealed class LookupBeneficiaryHandler(IAccountModuleApi accounts, ICustomerModuleApi customers) : IRequestHandler<LookupBeneficiaryQuery, BeneficiaryLookupDto>
{
    public async Task<BeneficiaryLookupDto> Handle(LookupBeneficiaryQuery query, CancellationToken cancellationToken)
    {
        var account = await accounts.FindByAccountNumberAsync(query.AccountNumber, cancellationToken);
        if (account is not { CanTransact: true })
        {
            throw new NotFoundException("No active account with that number was found in this bank.");
        }

        var holder = await customers.GetCustomerAsync(account.CustomerId, cancellationToken);
        return new BeneficiaryLookupDto(account.MaskedAccountNumber, holder?.DisplayName ?? "Account holder", account.Currency);
    }
}

internal sealed class ListTransfersValidator : AbstractValidator<ListTransfersQuery>
{
    public ListTransfersValidator()
    {
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, Paging.MaxPageSize);
        RuleFor(q => q.Status).IsInEnum().When(q => q.Status.HasValue);
        RuleFor(q => q.Type).IsInEnum().When(q => q.Type.HasValue);
    }
}

internal sealed class LookupBeneficiaryValidator : AbstractValidator<LookupBeneficiaryQuery>
{
    public LookupBeneficiaryValidator() =>
        RuleFor(q => q.AccountNumber).NotEmpty().Matches("^[0-9]{12}$").WithMessage("Enter the 12-digit account number.");
}
