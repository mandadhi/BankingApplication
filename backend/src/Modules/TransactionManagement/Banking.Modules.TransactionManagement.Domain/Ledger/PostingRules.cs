using Banking.BuildingBlocks.Domain;
using Banking.Modules.TransactionManagement.Domain.Transactions;

namespace Banking.Modules.TransactionManagement.Domain.Ledger;

/// <summary>The accounting model: which accounts each kind of transaction debits and credits.</summary>
public static class PostingRules
{
    public static IReadOnlyList<PostingLine> For(FinancialTransaction t, LedgerAccount? source, LedgerAccount? destination, string debitText, string creditText)
    {
        switch (t.Type)
        {
            case TransactionType.Deposit:
                return
                [
                    PostingLine.Internal(InternalAccountRole.Cash, EntryDirection.Debit, t.Amount, t.Currency, creditText),
                    PostingLine.Customer(Required(destination), EntryDirection.Credit, t.Amount, t.Currency, creditText),
                ];
            case TransactionType.OpeningBalance:
                return
                [
                    PostingLine.Internal(InternalAccountRole.OpeningBalances, EntryDirection.Debit, t.Amount, t.Currency, creditText),
                    PostingLine.Customer(Required(destination), EntryDirection.Credit, t.Amount, t.Currency, creditText),
                ];
            case TransactionType.Withdrawal:
                return
                [
                    PostingLine.Customer(Required(source), EntryDirection.Debit, t.Amount, t.Currency, debitText),
                    PostingLine.Internal(InternalAccountRole.Cash, EntryDirection.Credit, t.Amount, t.Currency, debitText),
                ];
            case TransactionType.InterbankTransfer:
                // Clearing is carried in the sending currency; the receiving bank converts at the agreed rate.
                return
                [
                    PostingLine.Customer(Required(source), EntryDirection.Debit, t.Amount, t.Currency, debitText),
                    PostingLine.Internal(InternalAccountRole.InterbankClearing, EntryDirection.Credit, t.Amount, t.Currency, debitText),
                ];
            case TransactionType.Transfer when t.Currency == t.DestinationCurrency:
                return
                [
                    PostingLine.Customer(Required(source), EntryDirection.Debit, t.Amount, t.Currency, debitText),
                    PostingLine.Customer(Required(destination), EntryDirection.Credit, t.DestinationAmount, t.DestinationCurrency, creditText),
                ];
            case TransactionType.Transfer:
                // Each currency balances on its own, through the bank's currency position.
                return
                [
                    PostingLine.Customer(Required(source), EntryDirection.Debit, t.Amount, t.Currency, debitText),
                    PostingLine.Internal(InternalAccountRole.ForeignExchange, EntryDirection.Credit, t.Amount, t.Currency, debitText),
                    PostingLine.Internal(InternalAccountRole.ForeignExchange, EntryDirection.Debit, t.DestinationAmount, t.DestinationCurrency, creditText),
                    PostingLine.Customer(Required(destination), EntryDirection.Credit, t.DestinationAmount, t.DestinationCurrency, creditText),
                ];
            default:
                throw new DomainException(TransactionErrors.UnbalancedPosting, $"A {t.Type} is posted by compensating its original transaction.");
        }
    }

    private static LedgerAccount Required(LedgerAccount? account) =>
        account ?? throw new DomainException(TransactionErrors.UnbalancedPosting, "The transaction is missing one of its accounts.");
}
