using Banking.Modules.AccountManagement.Domain.Common;

namespace Banking.Modules.AccountManagement.Domain.Accounts;

/// <summary>
/// A point-in-time balance obtained from the balance provider (the future Ledger module). Account Management never
/// stores or changes balances; it only reads them to enforce rules such as "close only at zero balance".
/// </summary>
public sealed record AccountBalanceReference(AccountId AccountId, Money LedgerBalance, Money AvailableBalance, DateTimeOffset AsOfUtc, string Source);
