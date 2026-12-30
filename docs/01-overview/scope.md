# Scope

This page states what the initialization delivers, what is only modelled, and what is explicitly out of scope.
"Implemented" means it runs end to end through the API and is covered by tests. Where only a placeholder exists, it
says so.

## Status legend

| Status | Meaning |
|---|---|
| **Implemented** | Reachable through the API (and UI where stated), enforced by authorization, covered by tests. |
| **Domain-only** | Business rules exist in the domain model and are unit-tested, but there is no use case (command handler), no endpoint and no UI. |
| **Planned** | Not built. At most a README placeholder. |

## In scope: Account Management, first slice

| Capability | Status | Notes |
|---|---|---|
| Open an account request (staff) | Implemented | `POST /api/v1/accounts`. Creates the account in `PendingApproval`. Teller or manager only at assigned branches; bank admin anywhere. |
| List accounts in the caller's scope | Implemented | `GET /api/v1/accounts` with status, branch and customer filters and paging. Filters narrow the scope; they never widen it. UI dashboard shows this list. |
| Get one account with status history | Implemented | `GET /api/v1/accounts/{id}`. Out-of-scope accounts return 404. |
| Read an account balance | Implemented (adapter) | `GET /api/v1/accounts/{id}/balance`. Balances come from `IAccountBalanceProvider`. Only a **synthetic** provider exists (Development/Testing). Every other environment returns 503 until a real ledger integration exists. |
| Customer eligibility check on opening | Implemented (adapter) | Through `ICustomerEligibilityService`. Synthetic in Development/Testing; elsewhere it fails closed (503). |
| Account number generation | Implemented | 12 digits from SQL sequence `account.AccountNumberSequence` plus a Luhn check digit. Lists show the masked form only. |
| Approve (activate) with maker-checker | Domain-only | `BankAccount.Activate` enforces that the approver differs from the requester. Permission `accounts.approve` exists but no endpoint uses it. |
| Reject a pending account | Domain-only | `BankAccount.Reject` (reason required). |
| Freeze / unfreeze | Domain-only | `BankAccount.Freeze` / `Unfreeze` (reason required). Permission `accounts.freeze` exists, no endpoint. |
| Close | Domain-only | `BankAccount.Close` requires a zero ledger balance reference in the account's currency. Permission `accounts.close` exists, no endpoint. |
| Integration events for all lifecycle changes | Implemented for Created; contracts only for others | All six integration event contracts exist and the mapper handles all of them. Only `AccountCreated` is ever raised at runtime, because only opening has a use case. There are no in-process subscribers yet. |
| Audit of commands and denied requests | Implemented | `audit.AuditEntries`, outcomes Succeeded / Failed / Denied. |

## In scope: platform foundation

Implemented: JWT bearer authentication, role → permission mapping contributed by modules, data scope from bank-owned
access profiles, audit trail, transactional outbox, structured logging with masking, OpenTelemetry tracing and
metrics, health checks, rate limiting, security headers, ProblemDetails errors, API versioning, OpenAPI, CI pipeline,
Dockerfiles and a local docker-compose stack.

## Out of scope for initialization

| Item | Status |
|---|---|
| Payment Management, Loan Management modules | Planned. README placeholders in `backend/src/Modules/<Name>/README.md`. |
| Card and Notification modules | Planned. No folders yet; mentioned in architecture documents only. |
| Ledger / balances of record | **Implemented** in [Transaction Management](../03-architecture/transaction-management.md). Account Management deliberately holds no balance. |
| Real integrations (core banking, KYC, payment networks) | Out of scope. No real banking integration exists or is simulated beyond synthetic development adapters. |
| Production identity provider integration | Planned. The API validates tokens from the authority in `Authentication:Schemes:Bearer:Authority` and refuses to start without one outside Development and Testing; no production authority is configured yet. The React app's OIDC mode is not implemented. |
| Idempotency keys on write endpoints | Implemented for `/transactions`; planned elsewhere. A retried `POST /accounts` creates a second account request. |
| Deployment pipeline, infrastructure as code, production hosting | Planned. |
| Microservices | Not planned until a module has a proven need to scale or deploy independently ([ADR-0001](../03-architecture/adr/0001-modular-monolith.md)). |

## Assumptions

- A single bank (no multi-tenancy).
- Supported currencies for new accounts: USD, EUR, GBP, INR (`SupportedCurrencies`). This list is a placeholder pending
  a product decision.
- Account types are reference data seeded by migration: `SAVINGS`, `CURRENT`, `SALARY`.
- Branch codes are 3–10 uppercase letters or digits. There is no branch master data yet; codes are validated by format only.
