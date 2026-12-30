using Banking.BuildingBlocks.Domain;

namespace Banking.Modules.FundTransfer.Domain;

/// <summary>Amount rules shared by the ledger and transfers. Amounts are decimal with at most two decimal places.</summary>
public static class MoneyRules
{
    public const decimal MaximumAmount = 1_000_000_000m;

    public static decimal RequirePositive(decimal amount)
    {
        if (amount <= 0m || amount > MaximumAmount)
        {
            throw new DomainException(TransferErrors.InvalidAmount, "Amount must be greater than zero.");
        }

        if (decimal.Round(amount, 2) != amount)
        {
            throw new DomainException(TransferErrors.InvalidAmount, "Amount can have at most two decimal places.");
        }

        return amount;
    }
}

/// <summary>Stable error codes surfaced to API clients.</summary>
public static class TransferErrors
{
    public const string InvalidAmount = "transfer.invalid_amount";
    public const string InsufficientFunds = "transfer.insufficient_funds";
    public const string CurrencyMismatch = "transfer.currency_mismatch";
    public const string InvalidStatusTransition = "transfer.invalid_status_transition";
    public const string MakerCheckerViolation = "transfer.maker_checker_violation";
    public const string SourceNotActive = "transfer.source_account_not_active";
    public const string BeneficiaryNotFound = "transfer.beneficiary_not_found";
    public const string SameAccount = "transfer.same_account";
    public const string DailyLimitExceeded = "transfer.daily_limit_exceeded";
    public const string UnknownBank = "transfer.unknown_bank";
    public const string AccountNotActive = "ledger.account_not_active";
    public const string InternalDisabled = "transfer.internal_disabled";
    public const string InterbankDisabled = "transfer.interbank_disabled";
}
