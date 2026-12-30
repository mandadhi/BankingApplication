# Testing strategy

Audience: engineers working on the banking platform. For the tool choices behind this strategy, see
[ADR-0007: testing stack](../03-architecture/adr/0007-testing-stack.md).

## Goals

1. **Fail closed is tested.** Every security control (authentication, permissions, data scope, maker-checker,
   synthetic adapters outside Development) has at least one test showing the *denied* path.
2. **Boundaries are enforced by tests, not reviews.** Module isolation and layering are checked by architecture tests on every build.
3. **Real SQL Server for persistence behaviour.** Schema ownership, check constraints, sequences, row-version
   concurrency and the outbox are tested against SQL Server 2022, not an in-memory provider.
4. **Fast feedback first.** Most tests are pure unit tests that run in seconds without a database.

## Test pyramid

```mermaid
flowchart TB
    E2E["Browser E2E (planned: Playwright)"]
    API["API tests: WebApplicationFactory + real JWT validation (+ SQL Server for end-to-end)"]
    INT["Integration tests: module DbContext + migrations on SQL Server"]
    ARCH["Architecture tests: project graph + NetArchTest"]
    UNIT["Unit tests: Domain, Application handlers/validators, Platform behaviours; React components (Vitest)"]
    E2E --> API --> INT --> UNIT
    ARCH -.-> UNIT
```

| Layer | Project | Database | Typical run time |
|---|---|---|---|
| Domain unit | `backend/tests/AccountManagement/AccountManagement.Domain.Tests` | none | ~3 s |
| Application unit | `backend/tests/AccountManagement/AccountManagement.Application.Tests` (NSubstitute fakes) | none | ~4 s |
| Platform unit | `backend/tests/Platform.Tests` | none | ~3 s |
| Architecture | `backend/tests/Architecture.Tests` | none | ~2 s |
| Integration | `backend/tests/AccountManagement/AccountManagement.Integration.Tests` | SQL Server | ~15 s |
| API | `backend/tests/AccountManagement/AccountManagement.Api.Tests` | none for security/rate-limit tests; SQL Server for end-to-end tests | ~15 s |
| Frontend unit/component | `frontend/src/**/*.test.ts(x)` (Vitest + jsdom + Testing Library) | none | ~3 s |
| Browser E2E | not implemented | — | — |

## Tooling (backend)

- **xUnit v3** on **Microsoft.Testing.Platform** (`global.json` sets `"test": { "runner": "Microsoft.Testing.Platform" }`).
  Test projects are executables; `dotnet test --solution ...` is the entry point.
- **Shouldly** for assertions and **NSubstitute** for test doubles. Both are BSD-3-Clause. FluentAssertions 8 and Moq were rejected for licensing reasons.
- **NetArchTest.Rules** plus a csproj graph parser (`ProjectGraph`) for architecture rules.
- **Testcontainers.MsSql** (`mcr.microsoft.com/mssql/server:2022-latest`) when no external SQL Server is configured.
- **Microsoft.Testing.Extensions.CodeCoverage** for coverage (Cobertura or VS XML). Every test project references it;
  without it `--coverage` makes that test app exit with code 5 ("Zero tests ran").
- Test projects are detected by their location under `/tests/` in `Directory.Build.props`: they get `IsTestProject`,
  `OutputType=Exe`, a global `using Xunit`, and relaxed naming analyzers (`Method_State_Expected` names).

## Database-backed tests

`backend/tests/Shared/SqlServerTestDatabase.cs` decides where tests get SQL Server:

| Situation | Behaviour |
|---|---|
| `BANKING_TEST_SQLSERVER` is set | Uses that server. Each fixture creates a uniquely named database `BankingTests_<guid>` and drops it afterwards. |
| Not set, Docker available | Starts a SQL Server 2022 container through Testcontainers. |
| Neither available | Database tests are **skipped with a reason**. Unit, architecture and API security tests still run. |
| `BANKING_TEST_REQUIRE_DATABASE=true` and no database | Database tests **fail** (CI sets this so a missing database can never turn into a green build). |

Local example with LocalDB (Windows):

```bash
cd backend
export BANKING_TEST_SQLSERVER='Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True'
export BANKING_TEST_REQUIRE_DATABASE=true
dotnet test --solution BankingPlatform.sln
```

## Authentication in tests

The API tests never bypass authentication. `backend/tests/Shared/TestJwt.cs` creates an HMAC key **per test run**
(issuer `banking-tests`, audience `banking-platform-api`), and `BankingApiFactory` configures JwtBearer to trust
that key in the `Testing` environment. The tests therefore go through the production authentication, permission
and scope pipeline, including tokens signed with another key (401) and unknown role claims (no permissions).

## Frontend

- **Vitest** (configured in `frontend/vitest.config.ts`) with **jsdom** and **Testing Library**; tests sit next to
  the code as `*.test.ts(x)`.
- `frontend/src/test/helpers.tsx` provides `fakeJwt`/`validToken` (unsigned tokens; the client never uses token
  contents for authorization), `mockFetch`, and `renderRoutes`/`renderWithQuery` (memory router and a fresh query
  cache per test). `.env.test` selects development-token mode.
- HTTP is tested by mocking `fetch` (or a module's `api/` object in page tests). Components are tested through the
  rendered DOM by role and text, not internals.
- **Node.js 22.22+ or 24 is required** (`.nvmrc` = 24). On Node 23.6 the test workers fail to start because
  jsdom's `undici` dependency cannot load. The build works on Node 23, but the tests do not.

### End-to-end readiness (not implemented)

Playwright is the recommended tool. It is Apache-2.0, supports Chromium, Firefox and WebKit, and has first-class
CI support. It is **not installed**. Planned critical journeys, to run against the docker-compose stack with
development tokens:

1. Sign in with a development token → shell shows the user's roles and navigation filtered by permissions.
2. Teller opens the accounts dashboard → sees only BR001 accounts with masked numbers; status filter works.
3. Customer → sees only their own accounts; navigating to another customer's account shows "not found".
4. Expired or invalid token → redirected to sign-in with a safe `returnUrl`.
5. User without `accounts.read` → `/accounts` route redirects to `/forbidden`.
6. API unavailable (503) → error state with a retry action and the correlation ID shown.

## Coverage

Coverage is collected per test assembly. There is **no merged report yet**; add ReportGenerator or SonarQube to merge
the results. Latest local run (Release, LocalDB):

| Test assembly | Scope measured | Line | Branch |
|---|---|---|---|
| AccountManagement.Domain.Tests | Domain + BuildingBlocks.Domain | 89.7 % | 85.1 % |
| AccountManagement.Api.Tests | All assemblies loaded by the host | 70.0 % | 52.4 % |

No coverage threshold is enforced yet. Recommended gate once a merged report exists: ≥ 80 % line coverage on
`*.Domain` and `*.Application`, and no decrease on new code (SonarQube "new code" condition).

## Running everything

```bash
# Backend
cd backend
dotnet build BankingPlatform.sln --configuration Release
dotnet test --solution BankingPlatform.sln --no-build --configuration Release \
  --report-xunit-trx --coverage --coverage-output-format cobertura

# Frontend (Node 22.22+/24)
cd ../frontend
npm ci
npm run format:check
npm run lint
npm run test:ci
```

## Transaction Management suites

`backend/tests/TransactionManagement`: Domain, Application, Integration and Api. The last two run the whole API on SQL
Server with production's retry strategy, and cover simultaneous withdrawals, opposite transfers, repeated keys and
reversals, rollback with another module, database immutability, the ledger import and Fund Transfer's money flows. After
each money test the ledger is checked: every transaction balances, and every balance equals its entries.

## Latest verified results

| Suite | Result |
|---|---|
| Backend, Debug, SQL Server 2022 container, 2026-12-30 | **216 / 216 passed**, 0 skipped |
| Frontend, 2026-12-30 | **75 / 75 passed** in 22 files |
| Backend, Release, LocalDB, `BANKING_TEST_REQUIRE_DATABASE=true` | **127 / 127 passed**, 0 skipped |
| Frontend (React), Node 26.14 | **30 / 30 passed** in 10 files |

## Rules for new code

- Every new command or query: a handler test for the success path and for each denial (permission, scope, business rule).
- Every new request type must carry `[RequiresPermission]`. The architecture test fails otherwise.
- Every new aggregate state transition: domain tests for allowed **and** rejected transitions.
- Every new table or constraint: an integration test against SQL Server.
- Every new endpoint: an API test for 401, 403/404 (scope) and validation (400).
- Never assert on, or log, full account numbers, tokens or personal data in test output.
