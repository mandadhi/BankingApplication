# ADR-0011: Transaction Management owns the ledger, and posts inside the caller's transaction

- Status: Accepted
- Date: 2026-12-30

## Context

The platform needed deposits, withdrawals, transfers, reversals, history and limits on a double-entry ledger. Balances
already existed in Fund Transfer's single-entry ledger. There must be one set of balances, and a payment and its
postings must be atomic.

## Decision

1. A new module, Transaction Management, owns the ledger and all balances. Fund Transfer keeps its API and rules but
   posts through `ILedgerPostingApi`; Account Management reads balances through `ITransactionModuleApi`.
2. `ILedgerPostingApi.PostAsync` takes the caller's open `DbTransaction`. This is the one exception to "no commands
   between modules" ([module communication](../module-communication.md)). Each module still uses only its own `DbContext`.
3. Concurrency is controlled by locking the account rows, not by optimistic retries.
4. Existing balances and entries are imported by a migration. The old tables are kept and made read-only.

## Alternatives considered

- **A second ledger beside the old one**: two balances for one account. Rejected.
- **Posting by integration events**: a transfer could be accepted and then fail to post, which needs compensation.
  Rejected while all modules share one database.
- **`TransactionScope`**: hides which work is included and can escalate to a distributed transaction.

## Consequences

- Transfers and postings commit together, with one connection and no distributed transaction.
- The contract depends on a shared database. The import migration reads three other schemas, once.
- Every posting to one account is serialized; different accounts do not wait for each other.

## Follow-ups and revisit triggers

- If either module gets its own database, replace the shared transaction with a reservation and confirmation.
- Drop the retired `transfer.Ledger*` tables once their retention period ends.
