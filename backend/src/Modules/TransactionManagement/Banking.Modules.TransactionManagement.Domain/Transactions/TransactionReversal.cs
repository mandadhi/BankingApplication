namespace Banking.Modules.TransactionManagement.Domain.Transactions;

/// <summary>Links a reversed transaction to the transaction that compensated it. At most one per original.</summary>
public sealed class TransactionReversal
{
    public const int MaxReasonLength = 500;

    private TransactionReversal()
    {
    }

    internal TransactionReversal(FinancialTransaction original, FinancialTransaction reversal, string reason, string reversedBy, DateTimeOffset nowUtc)
    {
        Id = Guid.CreateVersion7();
        OriginalTransactionId = original.Id;
        OriginalReference = original.Reference;
        ReversalTransactionId = reversal.Id;
        ReversalReference = reversal.Reference;
        Reason = reason;
        ReversedBy = reversedBy;
        ReversedAtUtc = nowUtc;
    }

    public Guid Id { get; private set; }

    public Guid OriginalTransactionId { get; private set; }

    public string OriginalReference { get; private set; } = string.Empty;

    public Guid ReversalTransactionId { get; private set; }

    public string ReversalReference { get; private set; } = string.Empty;

    public string Reason { get; private set; } = string.Empty;

    public string ReversedBy { get; private set; } = string.Empty;

    public DateTimeOffset ReversedAtUtc { get; private set; }
}
