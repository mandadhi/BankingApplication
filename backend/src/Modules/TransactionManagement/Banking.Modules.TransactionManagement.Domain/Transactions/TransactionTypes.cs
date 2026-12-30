namespace Banking.Modules.TransactionManagement.Domain.Transactions;

/// <summary>Persisted values; never renumber.</summary>
public enum TransactionType
{
    Deposit = 1,
    Withdrawal = 2,
    Transfer = 3,
    Reversal = 4,
    InterbankTransfer = 5,
    InterbankReturn = 6,
    OpeningBalance = 7,
}

/// <summary>
/// Initiated → Processing → Completed | Failed; Completed → Reversed. Failed and Reversed are terminal.
/// Persisted values; never renumber.
/// </summary>
public enum TransactionStatus
{
    Initiated = 1,
    Processing = 2,
    Completed = 3,
    Failed = 4,
    Reversed = 5,
}

/// <summary>Where the transaction came from. Persisted values; never renumber.</summary>
public enum TransactionChannel
{
    Branch = 1,
    Online = 2,
    Interbank = 3,
    System = 4,
}

public static class TransactionStatusRules
{
    private static readonly Dictionary<TransactionStatus, TransactionStatus[]> Allowed = new()
    {
        [TransactionStatus.Initiated] = [TransactionStatus.Processing],
        [TransactionStatus.Processing] = [TransactionStatus.Completed, TransactionStatus.Failed],
        [TransactionStatus.Completed] = [TransactionStatus.Reversed],
        [TransactionStatus.Failed] = [],
        [TransactionStatus.Reversed] = [],
    };

    public static bool CanTransition(TransactionStatus from, TransactionStatus to) => Allowed[from].Contains(to);
}
