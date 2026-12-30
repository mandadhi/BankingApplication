# Transaction Management API

Base path `/api/v1/transactions`. Errors, versioning and paging follow the [conventions](api-conventions.md). The live
document is `/openapi/v1.json` in Development; the committed `openapi.yaml` covers accounts only.

| Method | Path | Permission | Request → result |
|---|---|---|---|
| POST | `deposit` | `transactions.cash.post` | `{ accountId, amount, currency, description? }` → `Transaction` |
| POST | `withdraw` | `transactions.cash.post` | same |
| POST | `transfer` | `transactions.transfer` | `{ sourceAccountId, destinationAccountId, amount, currency, description? }` → `Transaction` |
| POST | `{transactionId}/reverse` | `transactions.reverse` | `{ reason }` → the reversal `Transaction` |
| GET | `` | `transactions.read` | `type, status, accountId, customerId, reference (part), from, to, sort=Date\|Amount\|Reference, descending, page, pageSize` → `PagedResult<Transaction>` |
| GET | `{transactionId}`, `reference/{reference}` | `transactions.read` | → `TransactionDetails` |
| GET | `accounts/{accountId}` | `transactions.read` | `page, pageSize` → `PagedResult<Transaction>` |
| GET | `summary` | `transactions.read` | `from, to, accountId?, customerId?` (default: last 30 days, at most 366) → totals per currency and day |
| GET | `flow` | `transactions.read` | `period=Month\|Quarter\|Year, on?, accountId?, customerId?` → `MoneyFlow`: credited and debited |
| GET | `limits` | `transactions.limits.read` | → `TransactionLimit[]` |
| PUT | `limits/{type}/{currency}` | `transactions.limits.manage` | `{ perTransaction, daily }` → `TransactionLimit` |

`from` and `to` are inclusive UTC days. `ledgerEntries` and `auditTrail` in the details are null without
`transactions.ledger.read` / `transactions.audit.read`; `initiatedBy` is null for customers.

The list, `summary` and `flow` need `accountId` or `customerId` unless the caller has `transactions.browse` (customers and
auditors); otherwise 400.

`flow` covers the calendar month, quarter or year containing the UTC day `on` (default today). It is read from the ledger,
from the viewed customer's side: a transfer between two of their accounts is one debit and one credit. Opening balances
are left out and currencies are never added together. Buckets are days for a month, months otherwise.

```ts
MoneyFlow { period, from, to,
            currencies: { currency, credited: { count, amount }, debited: { count, amount }, net }[],
            buckets: { start, currency, credited, debited }[] }
```

## Idempotency

`deposit`, `withdraw` and `transfer` require an `Idempotency-Key` header: 8–64 letters, digits, `-` or `_`; use a new
UUID per user decision.

| Situation | Response |
|---|---|
| New key | 201 and `Location` |
| Same key, same request | 200, the original transaction, `Idempotency-Replayed: true` |
| Same key, different request | 409 `transaction.idempotency_key_reused` |
| Network failure, 5xx or 409 without that code | Repeat with the **same** key |
| 422 | Refused and recorded. The key is used up |

## Errors

| Status | Code |
|---|---|
| 400 | Validation, including a missing key |
| 404 | Unknown, or outside the caller's data scope |
| 409 | `transaction.idempotency_key_reused`, `transaction.already_reversed`, concurrent change |
| 422 | `transaction.insufficient_funds`, `.account_not_active`, `.currency_mismatch`, `.limit_exceeded`, `.daily_limit_exceeded`, `.not_reversible`, `.maker_checker_violation`, `.transfers_disabled` |

Setting `transactions.ownTransfers.enabled` (default true) switches `transfer` off.
