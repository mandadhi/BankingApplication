# CI/CD

Audience: engineers and platform engineers. Workflow files live in `.github/workflows/` (also indexed in
`infrastructure/ci-cd/README.md`).

> **Status.** The workflows are written and syntax-checked (YAML parsed), but they have **not run on GitHub yet**:
> the repository was not under source control during initialization. Every step was run locally except the
> gitleaks scan, the Docker image builds, `docker compose config`, and the Linux Testcontainers path.

## `ci.yml`: continuous integration

Triggers: push to `main`, every pull request, manual dispatch. Workflow permissions: `contents: read`.
Concurrent runs for the same ref are cancelled.

```mermaid
flowchart LR
    subgraph parallel
      B[backend]
      F[frontend]
      S[secret-scan]
    end
    B --> C[containers]
    F --> C
```

### `backend` (ubuntu-latest)

| Step | Purpose | Fails the build when |
|---|---|---|
| `setup-dotnet` from `backend/global.json` (job runs in `backend/`) | Pinned SDK feature band | — |
| `dotnet restore` | NuGetAudit (`all` packages, level `low`) | Any known vulnerable direct or transitive package |
| `dotnet build -c Release` | Analyzers, `TreatWarningsAsErrors`, code style | Any warning |
| `dotnet test --solution ... --report-xunit-trx --coverage --coverage-output-format cobertura` | All 6 test projects; SQL Server 2022 via Testcontainers on the runner's Docker; `BANKING_TEST_REQUIRE_DATABASE=true` | Any failure, or database tests unable to get a database |
| `dotnet list package --vulnerable --include-transitive` | Human-readable vulnerability report (always runs) | — (report only; restore already enforces) |
| `dotnet ef migrations has-pending-model-changes` ×4 | Model/migration drift for `AccountManagementDbContext`, `CustomerManagementDbContext`, `IdentityAccessDbContext`, `AuditDbContext` | Model changed without a migration |
| `dotnet ef migrations script --idempotent` ×4 | Deployable SQL scripts | — |
| Artifacts | `backend-test-results` (TRX + Cobertura), `migration-scripts` | — |

### `frontend` (ubuntu-latest, runs in `frontend/`, Node from `frontend/.nvmrc` = 24)

`npm ci` → `npm run format:check` (Prettier) → `npm run lint` (ESLint, including module-boundary rules) →
`npm run test:ci` (Vitest) → `npm run build` (type check + production Vite build) →
`npm audit --audit-level=high` (fails on high/critical).

### `secret-scan`

Full-history checkout (`fetch-depth: 0`). Runs the gitleaks CLI container
(`ghcr.io/gitleaks/gitleaks:v8.21.2`, MIT) with `.gitleaks.toml`, redacted output, exit code 1 on findings.
`.gitleaks.toml` extends the default rules and allow-lists only `package-lock.json` and EF migration `*.Designer.cs`
files (hashes, not secrets). The gitleaks GitHub Action is not used because it requires a paid licence for
organisation repositories.

### `containers` (after backend and frontend)

Builds the API and UI images and validates `docker-compose.yml` with `docker compose config --quiet`, using
placeholder values for the required variables. The placeholders are not secrets and nothing is pushed.

## `sonar.yml`: static analysis (opt-in)

Runs only when the repository variable `SONAR_ENABLED` is `'true'`. It needs these settings:
- the variables `SONAR_HOST_URL` and `SONAR_PROJECT_KEY`;
- the secret `SONAR_TOKEN`.

It runs `dotnet-sonarscanner begin` → build → tests with `--coverage-output-format xml` (VS coverage XML, imported through
`sonar.cs.vscoveragexml.reportsPaths`) → `end`. Migrations and `node_modules` are excluded. Frontend analysis
(lcov) is not wired yet.

## `dependabot.yml`

Weekly updates for:
- **NuGet**: grouped `Microsoft.*/System.*`, OpenTelemetry and testing packages. MediatR major updates are ignored, because MediatR 13+ is commercially licensed and needs a licensing decision.
- **npm** (`/frontend`): React, tooling and testing packages grouped.
- **GitHub Actions**.
- **Docker base images**: API and UI Dockerfiles.

## Branch protection (recommended)

Require the `backend`, `frontend`, `secret-scan` and `containers` checks on `main`, plus at least one review and
linear history. See [branching-strategy.md](../09-development/branching-strategy.md).

## Hardening backlog

1. **Pin actions by commit SHA**. They are currently pinned by major tag (`@v4`); Dependabot keeps SHA pins current.
2. **Update the gitleaks image pin** to the latest v8 release, and consider pinning by digest.
3. Pin base images by digest for release builds.
4. Merge coverage (ReportGenerator) and add a coverage gate.
5. Add container image scanning (e.g. Trivy, Apache-2.0) and SBOM generation (`dotnet CycloneDX` / `docker sbom`).
6. Publish images to a registry with signed provenance (e.g. GitHub OIDC + cosign) once a deployment target exists.

## Continuous delivery

**Not implemented.** No workflow deploys anything. The intended procedure is in
[deployment-guide.md](deployment-guide.md) and the target topology in
[deployment-architecture.md](../03-architecture/deployment-architecture.md).
