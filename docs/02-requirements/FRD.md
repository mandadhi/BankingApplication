# Functional Requirements Document: Account Management (first slice)

Traces to the [BRD](BRD.md). Status values: **Implemented**, **Domain-only**, **Planned** (see
[scope](../01-overview/scope.md)). API details: [openapi.yaml](../05-api/openapi.yaml) and
[API conventions](../05-api/api-conventions.md).

## 1. Actors and authentication

- All endpoints except `/health/live` and `/health/ready` require an authenticated bearer token (fallback policy).
- Roles are read from the `role` claim; unknown roles are ignored. The subject is the `sub` claim.
- Data scope is loaded from `identity.UserAccessProfiles` by subject. A user without an active profile has no scope
  and sees nothing.
- Role-to-permission grants: [authorization matrix](../06-security/authorization-matrix.md).

## 2. Functional requirements

### FR-1 Open account request: Implemented (BR-1, BR-2, BR-10, BR-11)

`POST /api/v1/accounts` with `customerId`, `accountTypeCode`, `currency`, `branchCode`.

| # | Acceptance criterion | Result |
|---|---|---|
| 1 | Caller needs `accounts.create` (Bank Admin, Branch Manager, Teller). | Otherwise 403, audited as Denied |
| 2 | Branch must be within the caller's scope (global or assigned). | Otherwise 403 |
| 3 | Validation: customer ID not empty; account type 1–20 letters/underscore; currency in the supported list; branch code 3–10 alphanumerics. | Otherwise 400 ValidationProblemDetails |
| 4 | Account type must exist and be active. | Otherwise 422 `account.account_type_not_found` / `account.account_type_inactive` |
| 5 | Customer must be eligible per `ICustomerEligibilityService`. | Otherwise 422 `account.customer_not_eligible`; 503 if the service is unavailable |
| 6 | Account created in `PendingApproval`; requester = authenticated subject (never taken from the request body). | 201 with `Location` header and body `{accountId, maskedAccountNumber, status}` |
| 7 | Account number: 12 digits from `account.AccountNumberSequence` plus a Luhn check digit; unique index. | |
| 8 | Status history row (null → PendingApproval) and an `AccountCreated` outbox message are written in the same transaction. | |
| 9 | Audit entry with outcome Succeeded/Failed/Denied, actor, resource ID and correlation ID. | |

### FR-2 List accounts: Implemented (BR-8, BR-10)

`GET /api/v1/accounts?status=&branchCode=&customerId=&page=&pageSize=`

| # | Acceptance criterion |
|---|---|
| 1 | Requires `accounts.read` (all five roles). |
| 2 | Results are limited to the caller's scope: global roles see all; staff see assigned branches; customers see only their own accounts. Filters narrow the result and can never widen it. |
| 3 | Page ≥ 1; page size 1–100 (default 20). Status must be a defined value. Invalid input returns 400. |
| 4 | Each item shows the **masked** account number only. |
| 5 | Response is a paged result with `items`, `page`, `pageSize`, `totalCount`, `totalPages`. |

### FR-3 Get account details: Implemented (BR-7, BR-8)

`GET /api/v1/accounts/{accountId}`

| # | Acceptance criterion |
|---|---|
| 1 | Requires `accounts.read`. |
| 2 | Accounts outside the caller's scope return **404**, the same as non-existent accounts (no existence disclosure). |
| 3 | Response contains the full account number and the status history (from, to, reason, changed by, changed at). |

### FR-4 Get account balance: Implemented through an adapter (BR-9)

`GET /api/v1/accounts/{accountId}/balance`

| # | Acceptance criterion |
|---|---|
| 1 | Requires `accounts.balance.read`; same scope rule and 404 behaviour as FR-3. |
| 2 | Returns ledger balance, available balance, currency, as-of time and `source`. |
| 3 | In Development/Testing the synthetic provider returns deterministic fake values with `source = "synthetic"`. |
| 4 | In any other environment the provider is "Unavailable" and the endpoint returns 503 `dependency_unavailable`. Starting the API outside Development/Testing with a synthetic provider configured fails at startup. |

### FR-5 Current user: Implemented

`GET /api/v1/me` returns the subject ID, recognised roles, effective permissions and data scope as the server
computed them. The UI uses it to drive navigation; the server never relies on the UI for authorization.

### FR-6 Approve (activate) account: Domain-only (BR-2, BR-3)

| # | Acceptance criterion (domain, unit-tested) | Planned API behaviour |
|---|---|---|
| 1 | Only from `PendingApproval`. | 422 `account.invalid_status_transition` |
| 2 | Approver must differ from requester. | 422 `account.maker_checker_violation` |
| 3 | Sets `ActivatedAtUtc`, adds history, raises `AccountActivated`. | Requires `accounts.approve` and scope; audited |

### FR-7 Reject account: Domain-only (BR-4)

Only from `PendingApproval`; reason required (≤ 500 chars, `account.reason_required`); raises `AccountRejected`.
Planned permission: `accounts.approve`.

### FR-8 Freeze / unfreeze: Domain-only (BR-5)

Freeze only from `Active`; unfreeze only from `Frozen`; reason required; raises `AccountFrozen` / `AccountUnfrozen`.
Planned permission: `accounts.freeze`.

### FR-9 Close account: Domain-only (BR-6)

From `Active` or `Frozen`; reason required; requires an `AccountBalanceReference` for the same account and currency
with zero ledger balance (`account.balance_reference_mismatch`, `account.non_zero_balance`); sets `ClosedAtUtc`;
raises `AccountClosed`. Planned permission: `accounts.close`.

### FR-10 Lifecycle integration events: Partly implemented (BR-12)

Contracts in `Banking.Modules.AccountManagement.Contracts`: Created, Activated, Rejected, Frozen, Unfrozen, Closed.
Events carry IDs, customer ID and timestamps, never the account number. Published through the outbox at least once;
consumers must be idempotent. Only Created is produced today.

### FR-11 Idempotent create: Planned (BR-14)

Planned: `Idempotency-Key` header on `POST /accounts`, stored per subject, replaying the original response.

## 3. Non-functional requirements

| ID | Requirement | Status |
|---|---|---|
| NFR-1 | Errors use RFC 9457 ProblemDetails with `code`, `traceId`, `correlationId`; no stack traces. | Implemented |
| NFR-2 | Rate limiting per user (or IP when anonymous): 300 reads/min, 60 writes/min; 429 on excess. | Implemented |
| NFR-3 | Optimistic concurrency on accounts (rowversion); conflicts return 409. | Implemented (persistence); exercised by lifecycle commands once they exist |
| NFR-4 | Logs never contain tokens, passwords, full account numbers or unnecessary personal data. | Implemented by convention and masking; see [security architecture](../06-security/security-architecture.md) |
| NFR-5 | Health: `/health/live` (process) and `/health/ready` (database per module). | Implemented |
| NFR-6 | Tracing and metrics through OpenTelemetry; OTLP export when `OTEL_EXPORTER_OTLP_ENDPOINT` is set. | Implemented |
| NFR-7 | Security headers on all responses; HSTS outside Development. | Implemented |
| NFR-8 | Accessibility of the UI (skip link, landmarks, keyboard navigation). | Foundation implemented; no formal WCAG audit |

## 4. Traceability to tests

| Requirement | Tests |
|---|---|
| FR-1 | `CreateAccountHandlerTests`, `CreateAccountValidatorTests`, `AccountsEndToEndTests`, `ApiSecurityTests` |
| FR-2, FR-3 | `AuthorizationRulesTests`, `AccountPersistenceTests` (scope queries), `AccountsEndToEndTests` |
| FR-6 – FR-9 | `BankAccountLifecycleTests`, `ValueObjectTests` (domain) |
| NFR-2 | `RateLimitingTests` |
| FR-10 | `IntegrationEventMapperTests`, `AccountPersistenceTests` (outbox atomicity) |
| Boundaries | `Architecture.Tests` |

See [testing strategy](../07-testing/testing-strategy.md).
