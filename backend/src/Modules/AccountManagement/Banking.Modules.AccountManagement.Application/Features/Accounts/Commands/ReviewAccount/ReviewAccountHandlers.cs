using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Application.Abstractions;
using Banking.Modules.AccountManagement.Application.Authorization;
using Banking.Modules.AccountManagement.Domain.Accounts;
using FluentValidation;
using MediatR;

namespace Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.ReviewAccount;

/// <summary>Loads an account the caller may act on; out-of-scope accounts are reported as not found.</summary>
internal sealed class ScopedAccountLoader(IBankAccountRepository accounts, AccountAccessPolicy accessPolicy)
{
    public async Task<BankAccount> LoadAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var account = await accounts.GetByIdAsync(new AccountId(accountId), cancellationToken);
        if (account is null || !await accessPolicy.CanAccessStaffAsync(account.Branch.Code, cancellationToken))
        {
            throw new NotFoundException("Account", accountId);
        }

        return account;
    }
}

internal sealed class ApproveAccountHandler(ScopedAccountLoader loader, ICurrentUser currentUser, IAccountManagementUnitOfWork unitOfWork, TimeProvider time)
    : IRequestHandler<ApproveAccountCommand>
{
    public async Task Handle(ApproveAccountCommand command, CancellationToken cancellationToken)
    {
        var account = await loader.LoadAsync(command.AccountId, cancellationToken);
        account.Activate(currentUser.SubjectId!, time.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class RejectAccountHandler(ScopedAccountLoader loader, ICurrentUser currentUser, IAccountManagementUnitOfWork unitOfWork, TimeProvider time)
    : IRequestHandler<RejectAccountCommand>
{
    public async Task Handle(RejectAccountCommand command, CancellationToken cancellationToken)
    {
        var account = await loader.LoadAsync(command.AccountId, cancellationToken);
        account.Reject(command.Reason, currentUser.SubjectId!, time.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class RejectAccountValidator : AbstractValidator<RejectAccountCommand>
{
    public RejectAccountValidator()
    {
        RuleFor(c => c.AccountId).NotEmpty();
        RuleFor(c => c.Reason).NotEmpty().MaximumLength(BankAccount.MaxReasonLength);
    }
}
