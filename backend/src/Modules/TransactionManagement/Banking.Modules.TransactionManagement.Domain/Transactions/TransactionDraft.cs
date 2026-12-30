namespace Banking.Modules.TransactionManagement.Domain.Transactions;

/// <summary>What the ledger needs to know about a bank account. Read from Account Management, never stored as an account.</summary>
public sealed record AccountParty(Guid AccountId, Guid CustomerId, string BranchCode, string MaskedNumber, string Currency);

/// <summary>A caller's key for one money movement, plus a fingerprint of the request it was first used with.</summary>
public sealed record IdempotencyToken(string Key, string RequestHash);

/// <summary>A requested money movement, before any rule about balances, limits or account status is checked.</summary>
public sealed record TransactionDraft(
    TransactionType Type,
    TransactionChannel Channel,
    AccountParty? Source,
    AccountParty? Destination,
    decimal Amount,
    string Currency,
    string? Description,
    string InitiatedBy)
{
    /// <summary>What the destination receives; differs from <see cref="Amount"/> only for cross-currency transfers.</summary>
    public decimal DestinationAmount { get; init; } = Amount;

    public string DestinationCurrency { get; init; } = Currency;

    public IdempotencyToken? Idempotency { get; init; }

    /// <summary>Identifier of the record in the module that asked for this posting (a Fund Transfer transfer).</summary>
    public Guid? ExternalId { get; init; }

    public string? CorrelationId { get; init; }

    /// <summary>Statement text for the debited side; defaults to the description.</summary>
    public string? DebitText { get; init; }

    /// <summary>Statement text for the credited side; defaults to the description.</summary>
    public string? CreditText { get; init; }

    public IEnumerable<AccountParty> Parties => new[] { Source, Destination }.OfType<AccountParty>();
}
