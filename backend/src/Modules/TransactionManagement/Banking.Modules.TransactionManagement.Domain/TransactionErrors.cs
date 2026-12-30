namespace Banking.Modules.TransactionManagement.Domain;

/// <summary>Stable error codes surfaced to API clients.</summary>
public static class TransactionErrors
{
    public const string InvalidAmount = "transaction.invalid_amount";
    public const string CurrencyMismatch = "transaction.currency_mismatch";
    public const string InsufficientFunds = "transaction.insufficient_funds";
    public const string AccountNotActive = "transaction.account_not_active";
    public const string SameAccount = "transaction.same_account";
    public const string PerTransactionLimitExceeded = "transaction.limit_exceeded";
    public const string DailyLimitExceeded = "transaction.daily_limit_exceeded";
    public const string InvalidStatusTransition = "transaction.invalid_status_transition";
    public const string UnbalancedPosting = "transaction.unbalanced_posting";
    public const string NotReversible = "transaction.not_reversible";
    public const string AlreadyReversed = "transaction.already_reversed";
    public const string MakerCheckerViolation = "transaction.maker_checker_violation";
    public const string IdempotencyKeyReused = "transaction.idempotency_key_reused";
    public const string TransfersDisabled = "transaction.transfers_disabled";
    public const string InvalidLimit = "transaction.invalid_limit";
}
