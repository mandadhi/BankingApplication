# Test plan: initialization baseline

Audience: engineers and reviewers validating the platform foundation and the first Account Management slice.
Strategy and tooling: [testing-strategy.md](testing-strategy.md).

## Scope

In scope: building blocks, platform services (identity/authorization, audit, messaging, observability,
persistence), the Account Management module (account opening, listing, details, balance), the host API, and
the React shell and accounts dashboard.

Out of scope, because these are not implemented: the account lifecycle use cases Activate, Reject, Freeze, Unfreeze and
Close (domain only, no endpoints); payments, loans, cards and notifications; production identity
provider integration; real customer and balance integrations.

## Entry and exit criteria

| | Criteria |
|---|---|
| Entry | Solution builds in Release with zero warnings (warnings are errors); EF model has no pending changes. |
| Exit | All backend tests pass with `BANKING_TEST_REQUIRE_DATABASE=true`; all frontend tests pass; manual smoke test below passes; no high/critical dependency vulnerabilities (NuGetAudit, `npm audit`). |

## Automated coverage by project

### AccountManagement.Domain.Tests
- **Lifecycle (`BankAccountLifecycleTests`)**:
  - opening starts at `PendingApproval` with a history entry and a domain event;
  - inactive account type and non-UTC timestamp are rejected;
  - maker-checker: the requester cannot activate their own account;
  - freeze → unfreeze returns to Active;
  - freezing requires a reason;
  - close requires a zero balance reference for *the same* account;
  - terminal states reject every transition;
  - the status rules table matches the documented lifecycle.
- **Value objects (`ValueObjectTests`)**:
  - account identifier with Luhn check digit generated from the sequence, parse rejects invalid values, and `ToString()` is masked;
  - ISO currency;
  - branch code format;
  - non-empty customer id;
  - money currency mismatch.

### AccountManagement.Application.Tests
- **`CreateAccountHandlerTests`**:
  - persists a pending account requested by the caller;
  - branch outside the caller's scope → forbidden and nothing saved;
  - ineligible customer and unknown account type → business-rule violation;
  - customer verification unavailable → fails closed.
- **`CreateAccountValidatorTests`**: a valid command passes; each invalid field is reported.
- **`AuthorizationRulesTests`**:
  - global roles see every account;
  - customers see only their own accounts;
  - branch staff see only their assigned branches;
  - no scope sees nothing;
  - the role → permission grants match the [authorization matrix](../06-security/authorization-matrix.md).
- **`IntegrationEventMapperTests`**: every domain event maps to an integration event, and the created event carries no account number.

### Platform.Tests
- **Pipeline (`PipelineBehaviorTests`)**:
  - a request without `[RequiresPermission]` fails closed;
  - an anonymous caller is forbidden;
  - a missing permission is forbidden;
  - a granted permission reaches the handler;
  - validation fails before the handler runs.
- **Identity (`IdentityTests`)**: permission grants are aggregated across modules; unknown or ungranted roles are denied; branch access honours global scope and assigned branches.
- **Messaging (`MessagingTests`)**: the in-memory bus dispatches to every handler; the event-type registry resolves only registered (allow-listed) types; the outbox counts failed attempts and truncates the stored error.
- **Observability (`ObservabilityTests`)**: only well-formed correlation IDs are accepted; malformed inbound IDs are replaced; the masker shows only the last four characters.

### Architecture.Tests
- **Project graph**:
  - no cycles;
  - modules reference other modules only through `*.Contracts`;
  - shared code never references modules;
  - BuildingBlocks never reference Platform;
  - module layers point inward;
  - module Domain and Contracts do not reference Platform.
- **Assemblies (NetArchTest)**:
  - Domain has no infrastructure or MediatR dependencies;
  - Application has no infrastructure dependencies;
  - Contracts depend only on BuildingBlocks.Contracts;
  - every module request declares its permission;
  - handlers are internal and sealed;
  - repositories are not public.

### AccountManagement.Integration.Tests (SQL Server)
- Migrations create the module tables **and** the migrations history table in the `account` schema only.
- `SaveChanges` persists the aggregate, its status history and its outbox message in one transaction.
- Concurrent updates: the second writer gets a conflict (row version).
- The account number generator (SQL sequence plus Luhn) produces unique, valid numbers.
- List queries apply branch and customer scope in SQL.
- The database rejects an invalid status through a check constraint.

### AccountManagement.Api.Tests
- **Security (`ApiSecurityTests`)**:
  - liveness is anonymous and returns security headers;
  - a well-formed inbound correlation ID is echoed;
  - a missing token, or a token signed with another key, gets 401;
  - a customer creating an account gets 403, and the attempt is audited as Denied;
  - an unknown role claim grants nothing;
  - an invalid body gets ValidationProblemDetails;
  - API responses are not cacheable;
  - the OpenAPI document describes the accounts endpoints and the Bearer scheme.
- **Rate limiting (`RateLimitingTests`)**: exceeding the read limit returns 429 `application/problem+json` with code `rate_limited` and a `Retry-After` header; health endpoints are not rate limited.
- **End-to-end (`AccountsEndToEndTests`, SQL Server)**:
  - a teller creates an account, and the owner and the branch can read it while others cannot;
  - a teller cannot open an account at another branch;
  - an unknown customer gets 422 with a stable error code;
  - a user without an access profile sees no accounts.

### Frontend (Vitest + Testing Library, 30 tests)
Paths are relative to `frontend/src/`.

| Test file | Covers |
|---|---|
| `core/auth/authStore.test.ts` | Dev token accepted/rejected (format, expiry), refused in OIDC builds, restored from storage, sign-out clears storage and notifies, missing `exp` treated as expired |
| `core/auth/guards.test.tsx` | Anonymous → sign-in with return URL; session loaded from `/me` before rendering; API rejection signs out; missing permission → `/forbidden`; only in-app return URLs followed |
| `core/http/httpClient.test.ts` | Bearer token only on API calls (never other origins); ProblemDetails → `ApiError`; 401 ends the session; 5xx message includes correlation ID; network failure → status 0; 422 left to the screen |
| `core/navigation/navigation.test.ts` | Modules contribute navigation independently; entries filtered by permission and ordered |
| `core/notifications/notificationStore.test.ts` | Duplicates collapsed, at most five, auto-dismissed |
| `shared/components/StatusBadge/StatusBadge.test.tsx` | Humanized label and tone |
| `shared/lib/lib.test.ts` | `humanize`, query strings skip empty values |
| `app/router/routes.test.tsx` | Route tree built from modules: landing module, permitted navigation only, breadcrumbs, document title, profile; not-found page |
| `modules/account-management/api/accountsApi.test.ts` | Correct URL and only populated query parameters |
| `modules/account-management/pages/AccountsDashboardPage/AccountsDashboardPage.test.tsx` | Masked numbers and status summary rendered; API error with working retry; empty state; filter change reloads page 1 |

## Manual smoke test (development stack)

Preconditions:
- The API is running in Development against SQL Server, with migrations applied and the development seed loaded
  (see [deployment-guide.md](../08-devops/deployment-guide.md#local-development)).
- Development tokens have been created with `dotnet user-jwts` for `dev-admin`, `dev-teller`, `dev-customer` and `dev-manager`, with matching `role` claims.

The expected counts below hold for a freshly seeded database (9 synthetic accounts) before any accounts are created.
They were verified against LocalDB during initialization.

| # | Step | Expected |
|---|---|---|
| 1 | `GET /health/live` | 200, security headers, `X-Correlation-ID` |
| 2 | `GET /health/ready` | 200, checks `database-identity`, `database-audit`, `database-account` Healthy |
| 3 | `GET /api/v1/accounts` without a token | 401 |
| 4 | Same request with a token signed by a different key | 401 |
| 5 | `GET /api/v1/me` as teller | Roles `Teller`, branch scope `BR001` |
| 6 | `GET /api/v1/accounts` as admin / teller / customer | 9 / 5 (BR001 only) / 3 (own only) accounts; numbers masked |
| 7 | `GET /api/v1/accounts?status=Active` | Only Active accounts |
| 8 | `POST /api/v1/accounts` with an invalid body | 400 ValidationProblemDetails with `traceId` and `correlationId` |
| 9 | `POST` as teller for branch `BR002` | 403 |
| 10 | `POST` as customer | 403 |
| 11 | `POST` for a customer id not in the synthetic list | 422, `code` = `account.customer_not_eligible` |
| 12 | Valid `POST` as teller (BR001) | 201, `Location` header, masked account number, status `PendingApproval` |
| 13 | `GET /api/v1/accounts/{id}` as teller | Full 12-digit number and status history |
| 14 | `GET /api/v1/accounts/{id}/balance` | 200 with source `synthetic` |
| 15 | `GET` another customer's account as customer | 404 (not 403, so existence is not disclosed) |
| 16 | `SELECT * FROM account.OutboxMessages` | The created event row has `ProcessedOnUtc` set |
| 17 | `SELECT Outcome, COUNT(*) FROM audit.AuditEntries GROUP BY Outcome` | Rows with outcome 1 (Succeeded), 2 (Failed) and 3 (Denied) |
| 18 | API console log | No tokens, passwords or full account numbers |

UI smoke test (with `npm run dev` in `frontend/` on port 4200 proxying to the API):
1. Sign in with a teller token: the shell shows the Accounts navigation entry.
2. The dashboard lists BR001 accounts only, with masked numbers.
3. Sign out clears the session.

## Defect handling

Record each failure with:
- the correlation ID from the response;
- the test name;
- the environment.

Never attach tokens, connection strings or full account numbers to a defect report.
