using Banking.Modules.TransactionManagement.Domain.Ledger;
using Banking.Modules.TransactionManagement.Domain.Transactions;

namespace Banking.Modules.TransactionManagement.Application.Services;

/// <summary>How a transaction appears on one account's statement. The names are part of the statement API.</summary>
public static class StatementKinds
{
    public static string For(TransactionType type, EntryDirection direction) => type switch
    {
        TransactionType.Transfer => direction == EntryDirection.Debit ? "TransferOut" : "TransferIn",
        TransactionType.InterbankTransfer => "InterbankOut",
        _ => type.ToString(),
    };
}
