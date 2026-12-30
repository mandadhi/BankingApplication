using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.TransactionManagement.Domain;

/// <summary>Amount rules of the ledger. Amounts are decimal, positive, with at most two decimal places.</summary>
public static class MoneyRules
{
    public const decimal MaximumAmount = 1_000_000_000m;

    public static bool IsValid(decimal amount) =>
        amount > 0m && amount <= MaximumAmount && decimal.Round(amount, 2) == amount;

    public static decimal Require(decimal amount) =>
        IsValid(amount)
            ? amount
            : throw new DomainException(TransactionErrors.InvalidAmount, "Amount must be greater than zero, with at most two decimal places.");
}
