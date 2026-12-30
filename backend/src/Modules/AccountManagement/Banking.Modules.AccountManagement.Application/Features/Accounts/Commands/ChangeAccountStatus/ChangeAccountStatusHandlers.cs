using Banking.BuildingBlocks.Application.Security;
using Banking.Modules.AccountManagement.Application.Abstractions;
using Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.ReviewAccount;
using Banking.Modules.AccountManagement.Domain.Accounts;
using FluentValidation;
using MediatR;

namespace Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.ChangeAccountStatus;

internal sealed class FreezeAccountHandler(ScopedAccountLoader loader, ICurrentUser currentUser, IAccountManagementUnitOfWork unitOfWork, TimeProvider time)
    : IRequestHandler<FreezeAccountCommand>
{
    public async Task Handle(FreezeAccountCommand command, CancellationToken cancellationToken)
    {
        var account = await loader.LoadAsync(command.AccountId, cancellationToken);
        account.Freeze(command.Reason, currentUser.SubjectId!, time.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class UnfreezeAccountHandler(ScopedAccountLoader loader, ICurrentUser currentUser, IAccountManagementUnitOfWork unitOfWork, TimeProvider time)
    : IRequestHandler<UnfreezeAccountCommand>
{
    public async Task Handle(UnfreezeAccountCommand command, CancellationToken cancellationToken)
    {
        var account = await loader.LoadAsync(command.AccountId, cancellationToken);
        account.Unfreeze(command.Reason, currentUser.SubjectId!, time.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

internal sealed class FreezeAccountValidator : AbstractValidator<FreezeAccountCommand>
{
    public FreezeAccountValidator()
    {
        RuleFor(c => c.AccountId).NotEmpty();
        RuleFor(c => c.Reason).NotEmpty().MaximumLength(BankAccount.MaxReasonLength);
    }
}

internal sealed class UnfreezeAccountValidator : AbstractValidator<UnfreezeAccountCommand>
{
    public UnfreezeAccountValidator()
    {
        RuleFor(c => c.AccountId).NotEmpty();
        RuleFor(c => c.Reason).NotEmpty().MaximumLength(BankAccount.MaxReasonLength);
    }
}
