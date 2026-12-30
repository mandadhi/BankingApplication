# Contribution guide

## 1. Before you start

- Read the [project overview](../01-overview/project-overview.md), [scope](../01-overview/scope.md) and
  [coding standards](coding-standards.md).
- Check the [ADR index](../03-architecture/adr/README.md). If your change contradicts an accepted ADR, write a new ADR
  that supersedes it first.
- For a new module, follow [Adding a module](../03-architecture/modular-monolith-design.md#adding-a-module).

## 2. Local setup

Prerequisites:

| Tool | Version |
|---|---|
| .NET SDK | 10.0.1xx (see `global.json`); runtime **10.0.16 or later** (earlier 10.0 runtimes are affected by a security advisory) |
| Node.js | 24 LTS (`.nvmrc`); `package.json` accepts `^22.22.3 \|\| ^24.15.0`. Odd-numbered releases (for example 23) are not supported and the unit test runner fails on Node 23 |
| npm | 11 (`packageManager` in `package.json`) |
| SQL Server | LocalDB, a local SQL Server 2022, or the `sqlserver` service in `docker-compose.yml` |
| Docker | Optional; needed for Testcontainers and the compose stack |

Commands to run the backend, frontend and database are in the root `README.md` and the
[deployment guide](../08-devops/deployment-guide.md).

Secrets stay out of the repository: use `dotnet user-secrets` for the API's connection string and development JWT
signing key, and a git-ignored `.env` (from `.env.example`) for docker-compose.

## 3. Making a change

1. Create a branch as described in [branching strategy](branching-strategy.md).
2. Write the change with its tests:
   - domain rules → `*.Domain.Tests`;
   - handlers, validators, authorization rules → `*.Application.Tests`;
   - persistence, SQL, outbox → `*.Integration.Tests` (real SQL Server);
   - HTTP behaviour, authentication and authorization → `*.Api.Tests`;
   - new project or dependency → make sure `Architecture.Tests` still passes, and extend it if you introduce a new rule.
3. Database change: add an EF migration in the owning module only, then regenerate `backend/database/scripts`
   (`backend/database/README.md`).
4. New permission: add it to the module's `*Permissions` class and `IModulePermissionProvider`, put
   `[RequiresPermission]` on the request, and update [authorization-matrix.md](../06-security/authorization-matrix.md).
5. Update documentation in the same change: requirements status ([FRD](../02-requirements/FRD.md)),
   [scope](../01-overview/scope.md), API docs, and the relevant `docs/` pages.
6. Run the checks locally (next section).

## 4. Checks to run before opening a pull request

```bash
# Backend: build (warnings are errors) and all tests
cd backend
dotnet build BankingPlatform.sln
dotnet test --solution BankingPlatform.sln
#   with a database for integration and API end-to-end tests:
#   BANKING_TEST_SQLSERVER="Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True"

# EF model in sync with migrations (per module context)
dotnet tool restore
dotnet ef migrations has-pending-model-changes -p <project> -s <project> -c <DbContext>

# Frontend
cd ../frontend
npm ci
npm run format:check
npm run lint
npm run test:ci
npm run build
```

Without `BANKING_TEST_SQLSERVER` or Docker, database tests are **skipped** with a reason, not passed. CI sets
`BANKING_TEST_REQUIRE_DATABASE=true` so that they cannot be skipped there.

## 5. Pull requests

- Title in Conventional Commits form. Description: what, why, how it was tested, and any security, data or contract
  impact.
- Keep pull requests small and focused; separate refactoring from behaviour changes.
- Call out in the description: new permissions, changes to authorization or scope logic, new logged fields, new
  packages (with licence), migrations, and breaking contract changes.
- All CI checks must pass. Do not disable analyzers, tests or security checks to get a green build; fix the cause or
  document a justified suppression next to it.

## 6. Review checklist

- [ ] Boundaries respected (no cross-module references except Contracts).
- [ ] Every new request has `[RequiresPermission]`; scope is enforced server-side; out-of-scope reads return 404.
- [ ] No identity, role or customer identifiers trusted from the request body or query string.
- [ ] No secrets, tokens, full account numbers or unnecessary personal data in code, logs, tests or fixtures.
- [ ] Errors use the building-block exceptions; codes are stable and documented.
- [ ] Tests at the right level; no EF in-memory provider for persistence behaviour.
- [ ] Migrations reviewed (constraints, indexes, data loss); scripts regenerated.
- [ ] Docs and ADRs updated.

## 7. Security issues

Do not open a public issue or pull request for a vulnerability. Report it privately to the security team through
the bank's internal process. Synthetic data only: never use real customer data in development, tests, issues or
screenshots.
