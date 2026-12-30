# Deployment guide

Audience: engineers running the platform locally, and platform engineers preparing shared environments.

| Part | Status |
|---|---|
| [Local development](#local-development) | **Working**. Verified on Windows with LocalDB (backend). The React frontend was verified with its unit tests and builds. |
| [Local container stack](#local-container-stack) | Written; **not run locally** (no Docker on the initialization machine). |
| [Shared environments](#shared-environments-target-procedure) | **Target procedure, not automated.** No deployment pipeline or infrastructure-as-code exists yet. |

## Prerequisites

| Tool | Version | Notes |
|---|---|---|
| .NET SDK | 10.0.1xx (`backend/global.json`, roll-forward `latestFeature`) | **Runtime must be ≥ 10.0.16.** 10.0.9 and earlier are affected by CVE-2026-128145 (GHSA-jhxf-6qff-p2jg). |
| Node.js | 22.22+ or 24 (`frontend/.nvmrc` = 24) | Odd-numbered releases (e.g. 23) are unsupported. |
| npm | 11 (`packageManager` in `package.json`) | npm 10.9.2 has an install bug (`edgesOut`); use `npx -y npm@11 install` if stuck on it. |
| SQL Server | 2022, or LocalDB for Windows development | Or `docker compose up -d sqlserver`. |
| dotnet-ef | 10.0.16 (local tool) | `dotnet tool restore` |

## Local development

```bash
cd backend
dotnet tool restore
dotnet build BankingPlatform.sln

# 1. Connection string: user secrets, never appsettings
dotnet user-secrets set "ConnectionStrings:BankingPlatform" \
  "Server=(localdb)\\MSSQLLocalDB;Database=BankingPlatform_Dev;Trusted_Connection=True;TrustServerCertificate=True" \
  --project src/Host/BankingPlatform.Api

# 2. Development tokens (signing key goes to user secrets; sub = --name)
dotnet user-jwts create --project src/Host/BankingPlatform.Api --name dev-teller   --role Teller
dotnet user-jwts create --project src/Host/BankingPlatform.Api --name dev-admin    --role BankAdmin
dotnet user-jwts create --project src/Host/BankingPlatform.Api --name dev-manager  --role BranchManager
dotnet user-jwts create --project src/Host/BankingPlatform.Api --name dev-auditor  --role Auditor
dotnet user-jwts create --project src/Host/BankingPlatform.Api --name dev-customer --role Customer

# 3. Run (Development: applies migrations, seeds synthetic data, enables OpenAPI at /openapi/v1.json and /scalar)
dotnet run --project src/Host/BankingPlatform.Api --launch-profile http     # http://localhost:5080
```

```bash
# 4. Frontend (separate terminal)
cd frontend
npm ci
npm run dev          # http://localhost:4200, proxies /api and /health to :5080
```

Sign in on the UI with a token printed by `dotnet user-jwts create`. The subject must match one of the
`Identity:DevelopmentProfiles` in `appsettings.Development.json` (`dev-admin`, `dev-auditor`, `dev-manager`,
`dev-teller`, `dev-customer`). Data scope comes from that **server-side** profile, never from the token.
A valid token whose subject has no profile authenticates but sees nothing.

Development authentication is real JWT validation with a locally generated key. It is not a bypass, and it works only in
the `Development` environment. See [security-architecture.md](../06-security/security-architecture.md).

## Local container stack

See [docker-architecture.md](docker-architecture.md). In short: `cp .env.example .env`, fill in
`MSSQL_SA_PASSWORD` and `API_USER_SECRETS_DIR`, create tokens as in step 2 above, then `docker compose up --build`
(UI on `http://localhost:8081`, API on `http://localhost:5080`).

## Shared environments (target procedure)

> Not automated and not exercised. This is the procedure a deployment pipeline must implement. Topology:
> [deployment-architecture.md](../03-architecture/deployment-architecture.md).

### 1. Database (deployment principal)

1. Use the idempotent scripts produced by CI (`migration-scripts` artifact, the same content as `backend/database/scripts/`).
   Apply them with `sqlcmd -i` in this order: `00-identity-migrations.sql`, `00-audit-migrations.sql`, `01-account-migrations.sql`,
   `01-customer-migrations.sql`, `02-transaction-migrations.sql`, `03-fund-transfer-migrations.sql`.
   Each script is safe to re-run.
2. Run them with a **short-lived deployment principal** that holds DDL rights (e.g. `db_ddladmin`). Never use the
   application principal for this step.
3. Create or verify the runtime principal with `backend/database/scripts/90-least-privilege-app-user.sql`:
   - `account`: SELECT, INSERT and UPDATE, plus the sequence; no DELETE;
   - `customer`: SELECT and INSERT, UPDATE where rows change, no DELETE; the audit and KYC records are insert-only;
   - `identity`: read-only;
   - `audit`: INSERT only, with UPDATE and DELETE denied.

   The script does not cover the `settings`, `transfer` and `operations` schemas or writes to `identity` (sign-up) yet;
   the API needs them, so extend it first.

   Prefer Microsoft Entra / managed identity over SQL logins.
4. Populate `identity.UserAccessProfiles` and `identity.UserBranchAssignments` through the bank's access-management
   process. The development seeder never runs outside Development.

### 2. API configuration

The API image runs as non-root on port 8080. Configure it with environment variables or a secret store. **Never bake
values into the image or into `appsettings.json`.**

| Setting | Value | Why |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Staging` / `Production` | Enables fail-closed defaults: HSTS on, OpenAPI off, synthetic adapters refused, OIDC authority required. |
| `ConnectionStrings__BankingPlatform` | From the secret store (Key Vault, etc.), runtime principal, `Encrypt=True`, **no** `TrustServerCertificate` | Missing connection string fails start-up with a clear error. |
| `Database__ApplyMigrationsOnStartup` | `false` (already the default) | Schema changes are made only by the deployment principal. |
| `Database__SeedDevelopmentData` | `false` (default) | The seeder runs only in Development regardless. |
| `Authentication__Schemes__Bearer__Authority` | OIDC issuer URL of the bank's identity provider | **Required**: start-up throws without it outside Development and Testing. |
| `Authentication__Schemes__Bearer__ValidAudiences__0` | The API's registered audience | Tokens for other APIs are rejected. |
| `Authentication__RoleClaimType` | The IdP's role claim name (default `role`) | Unknown role values grant nothing. |
| `Cors__AllowedOrigins__0..n` | Exact UI origins (HTTPS) | Empty means no cross-origin access. Not needed if the UI is served from the same origin through a proxy. |
| `OpenApi__Enabled` | `false` (default) | Do not publish the API description publicly. |
| `Modules__AccountManagement__Integrations__CustomerVerification` / `__BalanceProvider` | `Unavailable` (default) until real adapters exist | `Synthetic` makes start-up fail outside Development and Testing. |
| `Modules__CustomerManagement__DocumentEncryptionKey` | 32 random bytes, base64 (`openssl rand -base64 32`), from the secret store | Encrypts customer documents. Empty: uploads answer 503. **Back it up: without it the files cannot be read.** |
| `RateLimiting__ReadPermitsPerMinute` / `WritePermitsPerMinute` | Defaults 300 / 60 per partition | Tune per environment. |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Collector endpoint | OTLP export is enabled only when this is set. |

**Forwarded headers:**
- The API calls `UseForwardedHeaders` for `X-Forwarded-For` and `X-Forwarded-Proto`, but **trusted proxies and
  networks are not configurable from settings yet**. Only loopback is trusted by default.
- Before deploying behind an ingress, add binding for `KnownNetworks`/`KnownProxies` (code change in
  `ServiceCollectionExtensions`). Otherwise client IPs (rate-limit partitions, audit) and scheme detection are wrong.

**Integrations:**
- No production customer-verification or balance adapter exists.
- With the default `Unavailable` mode, account creation and the balance endpoint return **503**. This is fail-closed by design.
- A shared environment cannot open accounts until real adapters are implemented.

### 3. Runtime platform

- **.NET runtime ≥ 10.0.16.** The `mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra` tag tracks the latest
  10.0 patch; pin a digest for each release.
- **Single API instance only** until the outbox processor gets a distributed lock or row claiming. With several
  instances, two instances may publish the same outbox message (see
  [module-communication.md](../03-architecture/module-communication.md)).
- **Probes:** liveness `GET /health/live`; readiness `GET /health/ready` (database checks).
- **TLS:** terminate at the ingress with HSTS, and forward `X-Forwarded-Proto`.
- **Logs:** JSON (compact) to stdout. Sensitive values are masked, and tokens and full account numbers are never logged.

### 4. UI

- Build with the `production` configuration (OIDC mode; development-token sign-in is disabled).
- **The OIDC sign-in flow is not implemented yet**, so a production UI build cannot sign anyone in today.
  Implement it (authorization code + PKCE with a certified library) before deploying the UI.
- Serve the UI image behind the same ingress. Allow request bodies of 6 MB on `/api/` for document uploads. The bundled nginx config proxies `/api` to a host named `api`; adjust it for
  the target platform.

### 5. Release checklist

- [ ] CI green on the release commit (backend, frontend, secret scan, containers).
- [ ] No pending model changes; migration scripts reviewed and applied by the deployment principal.
- [ ] Runtime principal is least-privilege; connection string comes from the secret store.
- [ ] Authority and audience configured; OpenAPI disabled; integrations are not `Synthetic`.
- [ ] Known proxies configured; CORS origins exact.
- [ ] Single instance (until the outbox supports scale-out).
- [ ] Image digests recorded; runtime ≥ 10.0.16.
- [ ] Rollback plan: the previous image digest. Migrations are forward-only, so write expand/contract migrations that keep the
      previous version working.
