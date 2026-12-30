using FluentValidation;

namespace Banking.Modules.AccountManagement.Application.Features.Accounts.Commands.ApplyForAccount;

internal sealed class ApplyForAccountValidator : AbstractValidator<ApplyForAccountCommand>
{
    public ApplyForAccountValidator()
    {
        RuleFor(c => c.AccountTypeCode).NotEmpty().MaximumLength(20).Matches("^[A-Za-z_]+$");
        RuleFor(c => c.Currency)
            .NotEmpty()
            .Must(c => c is not null && SupportedCurrencies.Codes.Contains(c.ToUpperInvariant()))
            .WithMessage("Currency is not supported.");
        RuleFor(c => c.BranchCode).NotEmpty().Matches("^[A-Za-z0-9]{3,10}$");
    }
}
