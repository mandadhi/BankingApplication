using Banking.Modules.TransactionManagement.Domain;
using Banking.Modules.TransactionManagement.Domain.Transactions;
using FluentValidation;

namespace Banking.Modules.TransactionManagement.Application.Features;

/// <summary>Validation shared by every money movement.</summary>
internal static class MoneyMovementRules
{
    public static IRuleBuilderOptions<T, string?> IdempotencyKey<T>(this IRuleBuilder<T, string?> rule) =>
        rule.NotEmpty().WithMessage("Send an Idempotency-Key header.")
            .Matches("^[A-Za-z0-9_-]{8,64}$").WithMessage("Idempotency-Key must be 8-64 letters, digits, hyphens or underscores.");

    public static IRuleBuilderOptions<T, decimal> MoneyAmount<T>(this IRuleBuilder<T, decimal> rule) =>
        rule.GreaterThan(0).LessThanOrEqualTo(MoneyRules.MaximumAmount)
            .Must(a => decimal.Round(a, 2) == a).WithMessage("Amount can have at most two decimal places.");

    public static IRuleBuilderOptions<T, string?> CurrencyCode<T>(this IRuleBuilder<T, string?> rule) =>
        rule.NotEmpty().Matches("^[A-Z]{3}$").WithMessage("Currency must be a three-letter ISO code.");

    public static IRuleBuilderOptions<T, string?> TransactionDescription<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(FinancialTransaction.MaxDescriptionLength);
}
