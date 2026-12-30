# Transaction Management

Owns every movement of money: the double-entry ledger, customer balances, transactions, reversals and limits.
Decision record: [ADR-0011](adr/0011-transaction-management-owns-the-ledger.md). API:
[transaction-management-api.md](../05-api/transaction-management-api.md).

## What was there before (analysis)

| Finding | Consequence |
|---|---|
| Fund Transfer held the only balances, in a single-entry ledger (`transfer.LedgerAccounts`, `transfer.LedgerEntries`) | A second ledger would have created two sets of balances. The ledger moved here instead, with its history |
| Account Management holds no balance and reads it through `IAccountBalanceProvider` | Only the adapter changed: it now asks this module |
| No idempotency keys; a repeated cash request posted twice | Keys are mandatory on the new endpoints |
| Concurrent postings were caught by a row version (409) | Replaced by row locks: the second posting waits, then decides on the new balance |
| No failed-transaction record, no reversals | Added |
| Fund Transfer had no tests | Its money flows are now covered by this module's integration tests |

## Boundaries

```mermaid
flowchart LR
    FT["Fund Transfer<br/>send money, FX, review, clearing, cash desk API"] -- "ILedgerPostingApi (same SQL transaction)" --> TM
    FT -- "ITransactionModuleApi (statement, allowance, balance)" --> TM
    AM["Account Management"] -- "ITransactionModuleApi (balance)" --> TM
    TM["Transaction Management<br/>ledger, balances, limits, reversals"] -- "IAccountModuleApi (status, owner, branch, currency)" --> AM
```

All arrows point at `*.Contracts` projects, which reference no module, so there is no project cycle. Accounts are
referenced by identifier without a foreign key, as between all schemas. A transaction also stores the masked number,
customer and branch as they were when it was made: that is what history and data-scope filters need, without
joining another module's tables.

| This module | Fund Transfer |
|---|---|
| Deposits and withdrawals by staff; transfers between a customer's **own** accounts in one currency | Payments to **other people** and other banks, currency conversion, high-value review |

Paying someone else is not possible through `/transactions/transfer`, because it would skip Fund Transfer's
beneficiary check and review.

## Accounting model

Entries are written from the bank's books. A customer balance is money the bank owes, so a **credit increases** it and
a **debit reduces** it: `balance = credits − debits`, never below zero.

| Transaction | Debit | Credit |
|---|---|---|
| Deposit | `CASH-ccy` | customer |
| Withdrawal | customer | `CASH-ccy` |
| Transfer | source customer | destination customer |
| Transfer with conversion | source customer; `FX-destination ccy` | `FX-source ccy`; destination customer |
| Interbank transfer | customer | `CLEARING-ccy` |
| Interbank return, Reversal | mirror of every original entry | |
| Opening balance | `OPENING-ccy` | customer |

- Debits equal credits **per currency** in every transaction; currencies are never added together.
- Customer accounts carry a balance, updated in the same transaction as their entries. The bank's internal accounts do
  not: their balance is the sum of their entries. A stored one would be a single row every deposit has to wait for.
- Amounts are `decimal`, at most two decimals, stored as `decimal(19,4)`.
- Posted entries are never changed or deleted. `SaveChanges` refuses it, and so does a trigger in the database.
  Corrections are new, compensating transactions.

## Lifecycle

```mermaid
stateDiagram-v2
    [*] --> Initiated
    Initiated --> Processing
    Processing --> Completed
    Processing --> Failed
    Completed --> Reversed
```

Only the aggregate changes the status; no API accepts one. Processing is synchronous, so clients see `Completed` or
`Failed`. A failed transaction has no entries.

## How a transaction runs

1. Permission, validation, ownership or branch check. Failures here are not recorded as transactions.
2. One SQL transaction starts and locks the accounts (`UPDLOCK`), always in the same order, so transfers in opposite
   directions cannot deadlock.
3. **After** the lock: idempotency key, account status, limits, balance. Two withdrawals of 4,000 and 3,000 from 5,000
   are therefore decided one after the other, and the second is refused.
4. Entries, balances, audit row and outbox event are written and committed together. A refusal commits a `Failed`
   transaction and returns 422.

`CK_LedgerAccounts_Balance` rejects a negative balance even if the code were wrong.

**Idempotency.** The key is unique per user and stored with a hash of the request. Same key and request: the original
result. Same key, other request: 409. After a lost response the client repeats the call with the same key; the UI does
this. A key whose transaction was refused stays refused: try again with a new key.

**Postings for another module** run in that module's open database transaction. The transfer and its ledger entries
commit together or not at all. A refusal throws and writes nothing here, because the caller owns the record of the attempt.

## Reversals

Only by a branch manager of a branch involved, never by the person who made the transaction, once, with a reason. Only
completed deposits, withdrawals (from either cash screen) and own-account transfers. Payments sent through Fund Transfer
cannot be reversed: the money already belongs to someone else, or has left the bank. A reversal is refused if the money has been spent, or if an account is not active. The original
keeps its entries and gets the status `Reversed`.

## Audit and observability

`transactions.TransactionAuditLogs` (append-only) records completed, failed and reversed transactions and limit
changes with actor and correlation id, in the same database transaction. The platform audit trail also records every
command, including those refused for lack of permission. Logs carry references and status, never account numbers.

## Upgrading an existing database

`ImportFundTransferLedger` copies the old ledger: same entry ids, balances and dates; both sides of an internal
transfer become one transaction; the bank's side is added. It checks that every balance equals its entries before and
after, and rolls back entirely if not. The old tables stay, read-only.

1. Back up the database and stop **all** instances of the API: an old version cannot post after the upgrade.
2. Apply the scripts in number order, or start the new version with migrations enabled.
3. A daily transfer limit changed under *Bank settings* is carried over. One set in configuration
   (`Modules:FundTransfer:DailyLimitPerAccount`, now removed) is not: set it under *Limits*.

The import cannot be undone by a down migration; restore the backup.

## Known limits

- Account status is read after the balance lock but belongs to another module. An account frozen in the milliseconds
  between that read and the commit can still complete that one transaction.
- Transfers between own accounts have no high-value review; the transfer limit applies.
- Days are UTC. There is no overdraft, interest, fee or multi-instance clearing support.
- The staff account pickers load the first 100 active accounts, like the existing cash desk.
- The existing `cash/*` and `transfers` endpoints still take no idempotency key, to stay compatible.
