using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Application.Abstractions;
using Banking.Modules.AccountManagement.Application.DTOs;
using Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.ReviewAccount;
using Banking.Modules.AccountManagement.Domain.Accounts;
using FluentValidation;
using MediatR;

namespace Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.CloseAccount;

/// <summary>The customer's side. Someone else's account is reported as not found.</summary>
internal sealed class CustomerClosureHandler(
    IBankAccountRepository accounts,
    ICurrentUser currentUser,
    IAccountBalanceProvider balances,
    IUnsettledTransferCheck transfers,
    IAccountManagementUnitOfWork unitOfWork,
    TimeProvider time)
    : IRequestHandler<RequestAccountClosureCommand>, IRequestHandler<WithdrawAccountClosureCommand>
{
    public async Task Handle(RequestAccountClosureCommand command, CancellationToken cancellationToken)
    {
        var account = await LoadOwnAsync(command.AccountId, cancellationToken);
        account.RequestClosure(
            command.Reason,
            currentUser.SubjectId!,
            await balances.GetBalanceAsync(account.Id, account.Currency, cancellationToken),
            await transfers.HasUnsettledAsync(account.Id, cancellationToken),
            time.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task Handle(WithdrawAccountClosureCommand command, CancellationToken cancellationToken)
    {
        var account = await LoadOwnAsync(command.AccountId, cancellationToken);
        account.WithdrawClosure(currentUser.SubjectId!, time.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task<BankAccount> LoadOwnAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var account = await accounts.GetByIdAsync(new AccountId(accountId), cancellationToken);
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        return account is not null && scope.CustomerId == account.CustomerId.Value
            ? account
            : throw new NotFoundException("Account", accountId);
    }
}

/// <summary>The bank's side: a manager of the account's branch, or an administrator.</summary>
internal sealed class ClosureDecisionHandler(
    ScopedAccountLoader loader,
    ICurrentUser currentUser,
    IAccountBalanceProvider balances,
    IUnsettledTransferCheck transfers,
    IAccountManagementUnitOfWork unitOfWork,
    TimeProvider time)
    : IRequestHandler<ApproveAccountClosureCommand>, IRequestHandler<DeclineAccountClosureCommand>
{
    public async Task Handle(ApproveAccountClosureCommand command, CancellationToken cancellationToken)
    {
        var account = await loader.LoadAsync(command.AccountId, cancellationToken);
        account.ApproveClosure(
            currentUser.SubjectId!,
            await balances.GetBalanceAsync(account.Id, account.Currency, cancellationToken),
            await transfers.HasUnsettledAsync(account.Id, cancellationToken),
            time.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task Handle(DeclineAccountClosureCommand command, CancellationToken cancellationToken)
    {
        var account = await loader.LoadAsync(command.AccountId, cancellationToken);
        account.DeclineClosure(command.Reason, currentUser.SubjectId!, time.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class GetPendingClosuresHandler(ICurrentUser currentUser, IAccountQueries queries)
    : IRequestHandler<GetPendingClosuresQuery, IReadOnlyList<ClosureQueueItemDto>>
{
    private const int MaxItems = 200;

    public async Task<IReadOnlyList<ClosureQueueItemDto>> Handle(GetPendingClosuresQuery query, CancellationToken cancellationToken)
    {
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        return await queries.ListPendingClosuresAsync(scope.IsGlobal ? null : scope.BranchCodes.ToArray(), MaxItems, cancellationToken);
    }
}

internal sealed class RequestAccountClosureValidator : AbstractValidator<RequestAccountClosureCommand>
{
    public RequestAccountClosureValidator()
    {
        RuleFor(c => c.AccountId).NotEmpty();
        RuleFor(c => c.Reason).NotEmpty().MaximumLength(BankAccount.MaxReasonLength);
    }
}

internal sealed class DeclineAccountClosureValidator : AbstractValidator<DeclineAccountClosureCommand>
{
    public DeclineAccountClosureValidator()
    {
        RuleFor(c => c.AccountId).NotEmpty();
        RuleFor(c => c.Reason).NotEmpty().MaximumLength(BankAccount.MaxReasonLength);
    }
}
