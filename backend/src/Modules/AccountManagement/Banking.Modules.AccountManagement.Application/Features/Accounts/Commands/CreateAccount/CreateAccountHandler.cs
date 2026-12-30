using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Application.Abstractions;
using Banking.Modules.AccountManagement.Application.DTOs;
using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.Common;
using MediatR;

namespace Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.CreateAccount;

internal sealed class CreateAccountHandler(
    ICurrentUser currentUser,
    IAccountTypeRepository accountTypes,
    IBankAccountRepository accounts,
    IAccountNumberGenerator numberGenerator,
    ICustomerEligibilityService customerEligibility,
    IAccountManagementUnitOfWork unitOfWork,
    TimeProvider time)
    : IRequestHandler<CreateAccountCommand, CreateAccountResult>
{
    public async Task<CreateAccountResult> Handle(CreateAccountCommand command, CancellationToken cancellationToken)
    {
        var branch = BranchReference.From(command.BranchCode);
        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        if (!scope.CanAccessBranch(branch.Code))
        {
            throw new ForbiddenAccessException("You can only open accounts at branches you are assigned to.");
        }

        var accountType = await accountTypes.GetByCodeAsync(command.AccountTypeCode.ToUpperInvariant(), cancellationToken)
            ?? throw new DomainException(AccountErrors.AccountTypeNotFound, $"Account type '{command.AccountTypeCode}' does not exist.");

        var customerId = CustomerId.From(command.CustomerId);
        var eligibility = await customerEligibility.CheckAsync(customerId, cancellationToken);
        if (eligibility.Status != CustomerEligibilityStatus.Eligible)
        {
            throw new DomainException(AccountErrors.CustomerNotEligible, eligibility.Reason ?? "The customer is not eligible for a new account.");
        }

        var account = BankAccount.Open(
            AccountId.New(),
            await numberGenerator.NextAsync(cancellationToken),
            customerId,
            accountType,
            Currency.From(command.Currency),
            branch,
            currentUser.SubjectId!,
            time.GetUtcNow());

        accounts.Add(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new CreateAccountResult(account.Id.Value, account.AccountNumber.Masked, account.Status.ToString());
    }
}
