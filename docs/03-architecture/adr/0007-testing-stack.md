# ADR-0007: Testing stack

- Status: Accepted
- Date: 2026-12-15

## Context

The project needs fast unit tests, real-database integration tests (SQL Server behaviours such as sequences, check constraints, rowversion and filtered indexes cannot be faked faithfully), in-memory API tests with real authentication, and architecture tests. Test dependencies must be permissively licensed (ADR-0006). The .NET 10 SDK runs `dotnet test` on Microsoft.Testing.Platform (MTP) when the repository opts in.

## Decision

**Backend**
- **xUnit v3** (`xunit.v3`) on **Microsoft.Testing.Platform**. `global.json` sets `"test": { "runner": "Microsoft.Testing.Platform" }`, and test projects are executables (`OutputType=Exe`, set for everything under `/tests/` by `Directory.Build.props`).
- **Shouldly** for assertions and **NSubstitute** for test doubles.
- **NetArchTest.Rules**, plus a csproj reference-graph parser (`backend/tests/Architecture.Tests/ProjectGraph.cs`), for architecture rules:
  - no cycles;
  - cross-module references only through Contracts;
  - inward-pointing layers;
  - `[RequiresPermission]` on every request;
  - handlers internal and sealed.
- **Testcontainers.MsSql** for SQL Server 2022 in integration and end-to-end tests:
  - `BANKING_TEST_SQLSERVER`: use an existing server (e.g. LocalDB) instead of a container;
  - otherwise a container is started; if Docker is unavailable the database tests are **skipped with a reason**;
  - `BANKING_TEST_REQUIRE_DATABASE=true`, set in CI, turns that skip into a failure so CI cannot pass silently without the database tests.
- **Microsoft.AspNetCore.Mvc.Testing** for API tests, using real JwtBearer validation with a per-run random signing key.
- **Microsoft.Testing.Extensions.CodeCoverage** (`--coverage --coverage-output-format cobertura|xml`). Every test project references it, because an MTP option that a test app does not register fails that app.
- TRX reports via xUnit's built-in `--report-xunit-trx`.

**Frontend**
- **Vitest** (Vite-native) with **jsdom** and **Testing Library** (`@testing-library/react`, `user-event`, `jest-dom`).
- Playwright is the intended end-to-end tool but is not installed yet.

## Alternatives considered

| Option | Why rejected |
|---|---|
| xUnit v2 / NUnit / MSTest | v2 is in maintenance. NUnit and MSTest are viable; xUnit v3 was chosen for native MTP support and team familiarity. |
| VSTest runner + coverlet | VSTest mode is not supported for MTP test projects with the .NET 10 `dotnet test`; coverlet's collector targets VSTest. |
| FluentAssertions 8, Moq | Licensing (ADR-0006). |
| EF Core InMemory or SQLite for integration tests | Do not reproduce SQL Server semantics (sequences, check constraints, rowversion, schemas). |

## Consequences

Positive
- Database behaviour is tested against the real engine.
- CI fails loudly when the database tests cannot run.
- Architecture rules are executable rather than documentation.

Negative
- Integration tests need Docker or a reachable SQL Server. Locally without either they are skipped, so a green local run is not proof.
- Coverage files are produced per test assembly; there is no merged report yet.
- The frontend test environment needs Node 22.22+ or 24 LTS. Node 23 fails to load jsdom's dependencies.

## Follow-ups and revisit triggers

- Add a merged coverage report (ReportGenerator, Apache-2.0) and coverage thresholds.
- Add Playwright end-to-end tests once the OIDC sign-in exists.
