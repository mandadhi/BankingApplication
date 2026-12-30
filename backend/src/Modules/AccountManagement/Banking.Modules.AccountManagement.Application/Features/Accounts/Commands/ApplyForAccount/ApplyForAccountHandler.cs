using Banking.BuildingBlocks.Application.Exceptions;
using Banking.BuildingBlocks.Application.Security;
using Banking.BuildingBlocks.Application.Settings;
using Banking.BuildingBlocks.Domain;
using Banking.Modules.AccountManagement.Application.Abstractions;
using Banking.Modules.AccountManagement.Application.DTOs;
using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.Common;
using MediatR;

namespace Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.ApplyForAccount;

internal sealed class ApplyForAccountHandler(
    ICurrentUser currentUser,
    IAccountTypeRepository accountTypes,
    IBankAccountRepository accounts,
    IAccountNumberGenerator numberGenerator,
    ICustomerEligibilityService customerEligibility,
    IAccountManagementUnitOfWork unitOfWork,
    IBankSettings settings,
    TimeProvider time)
    : IRequestHandler<ApplyForAccountCommand, CreateAccountResult>
{
    public async Task<CreateAccountResult> Handle(ApplyForAccountCommand command, CancellationToken cancellationToken)
    {
        if (!await settings.GetBooleanAsync(AccountSettings.ApplicationsEnabled, cancellationToken))
        {
            throw new DomainException(AccountErrors.ApplicationsClosed, "Online applications are paused right now. Please try again later or visit a branch.");
        }

        var scope = await currentUser.GetAccessScopeAsync(cancellationToken);
        if (scope.CustomerId is not { } ownCustomer)
        {
            throw new ForbiddenAccessException("Your sign-in is not linked to a customer record.");
        }

        var customerId = CustomerId.From(ownCustomer);
        var eligibility = await customerEligibility.CheckAsync(customerId, cancellationToken);
        if (eligibility.Status != CustomerEligibilityStatus.Eligible)
        {
            throw new DomainException(AccountErrors.CustomerNotEligible, eligibility.Reason ?? "Complete your profile before applying for an account.");
        }

        // Caps open applications per customer, so a script cannot flood the approval queue.
        var maxPending = await settings.GetIntegerAsync(AccountSettings.MaxPendingApplications, cancellationToken);
        if (await accounts.CountPendingForCustomerAsync(customerId, cancellationToken) >= maxPending)
        {
            throw new DomainException(AccountErrors.TooManyPendingApplications, $"You already have {maxPending} application{(maxPending == 1 ? "" : "s")} under review.");
        }

        var accountType = await accountTypes.GetByCodeAsync(command.AccountTypeCode.ToUpperInvariant(), cancellationToken)
            ?? throw new DomainException(AccountErrors.AccountTypeNotFound, $"Account type '{command.AccountTypeCode}' does not exist.");

        var account = BankAccount.Open(
            AccountId.New(),
            await numberGenerator.NextAsync(cancellationToken),
            customerId,
            accountType,
            Currency.From(command.Currency),
            BranchReference.From(command.BranchCode),
            currentUser.SubjectId!,
            time.GetUtcNow());

        accounts.Add(account);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new CreateAccountResult(account.Id.Value, account.AccountNumber.Masked, account.Status.ToString());
    }
}
