# Deployment architecture

Two topologies are described here:

1. **Local development**: implemented (`dotnet run` + `npm run dev` (Vite), or `docker-compose.yml`).
2. **Target production topology**: a **design only**. No infrastructure-as-code, orchestrator manifests or
   deployment pipeline exist in the repository.

## 1. Local development (implemented)

### Option A: processes on the developer machine

```mermaid
flowchart LR
    browser["Browser<br/>http://localhost:4200"] --> ng["Vite dev server<br/>(vite.config.ts proxy)"]
    ng -- "/api, /health" --> api["dotnet run<br/>BankingPlatform.Api<br/>http://localhost:5080"]
    api --> db[("SQL Server or LocalDB<br/>database from user-secrets")]
    secrets["user-secrets<br/>connection string,<br/>user-jwts signing key"] -.-> api
```

### Option B: `docker-compose.yml`

```mermaid
flowchart LR
    browser["Browser<br/>http://localhost:8081"] --> ui
    subgraph compose["docker compose (project: banking-platform)"]
        ui["ui<br/>nginx-unprivileged :8080<br/>SPA + /api proxy"] -- "http://api:8080" --> api
        api["api<br/>aspnet:10.0-noble-chiseled-extra :8080<br/>ASPNETCORE_ENVIRONMENT=Development"] --> sql
        sql[("sqlserver<br/>mssql/server:2022-latest<br/>volume sqlserver-data")]
    end
    env[".env (git-ignored)<br/>MSSQL_SA_PASSWORD,<br/>API_USER_SECRETS_DIR"] -.-> compose
    host["127.0.0.1 only:<br/>5080 → api, 8081 → ui,<br/>14333 → sqlserver"] -.-> compose
```

| Property | Value |
|---|---|
| Ports | Bound to `127.0.0.1` only: API 5080, UI 8081, SQL Server `${SQLSERVER_PORT:-14333}` |
| Users | API runs as non-root UID 1654 (chiseled, distroless); UI as nginx UID 101 |
| Secrets | SA password from `.env`; the dev JWT signing key from the developer's user-secrets folder, mounted read-only |
| Start order | `api` waits for the `sqlserver` health check (`sqlcmd SELECT 1`) |
| Database | API applies migrations and seeds synthetic data on start (Development settings) and connects as `sa` |
| Status | Files are written and validated syntactically; the stack has **not** been run on a machine with Docker during initialization. CI builds both images and validates the compose file. |

The compose stack is a development convenience, not a production template: it uses `sa`, the Development
environment, synthetic integrations and self-signed TLS trust (`TrustServerCertificate=True`).

## 2. Target production topology (design, not implemented)

```mermaid
flowchart TB
    users([Staff / customers]) --> waf["WAF + TLS termination<br/>(bank edge)"]
    waf --> cdn["Static hosting for SPA<br/>(nginx image or CDN)"]
    waf --> gw["Reverse proxy / API gateway<br/>/api/* → API"]
    subgraph cluster["Container platform (e.g. AKS / OpenShift / App Service)"]
        gw --> api1["API replica 1"]
        gw --> api2["API replica N"]
        worker["Outbox publisher<br/>(single active instance or lease)"]
    end
    api1 & api2 & worker --> sqlp[("SQL Server / Azure SQL<br/>private endpoint, TDE,<br/>least-privilege login")]
    api1 & api2 -. JWKS .-> idp["Bank IdP (OIDC)"]
    api1 & api2 & worker -. OTLP .-> obs["OpenTelemetry collector → logs/metrics/traces store"]
    kv["Secret store (Key Vault / Vault)"] -.-> cluster
    deploy["Deployment job<br/>idempotent migration scripts<br/>(db_ddladmin principal)"] --> sqlp
```

Design rules for the target environment:

| Area | Rule | Supported by code today? |
|---|---|---|
| Identity | `Authentication:Schemes:Bearer:Authority` and audience set to the bank IdP | Yes: start-up fails without an authority outside Development/Testing |
| Integrations | Real adapters for customer verification and balance; synthetic adapters are refused | Refusal yes; real adapters **not implemented** (`Unavailable` → 503) |
| Database changes | Apply `backend/database/scripts/*.sql` from the pipeline with a deployment principal; `Database:ApplyMigrationsOnStartup=false` | Scripts and setting exist |
| Runtime DB login | Least privilege per `backend/database/scripts/90-least-privilege-app-user.sql` (no DDL, append-only audit) | Template exists |
| Secrets | Connection strings and keys from a secret store via environment variables; nothing in `appsettings*.json` | Yes |
| Scale-out | Several API replicas behind the gateway | API is stateless; **rate limiter is per instance** and **outbox processor is single-instance** (disable it on replicas with `Messaging:Outbox:Enabled=false` and run one publisher, or add row claiming) |
| Proxies | Configure `ForwardedHeadersOptions.KnownProxies/KnownNetworks` for the gateway | Not configured yet |
| Health | Liveness `/health/live`, readiness `/health/ready` | Yes |
| Observability | `OTEL_EXPORTER_OTLP_ENDPOINT` set to the collector; JSON console logs collected by the platform | Yes |
| OpenAPI UI | `OpenApi:Enabled=false` in production | Default is false |
| TLS | TLS to the API and to SQL Server with trusted certificates (no `TrustServerCertificate`) | Configuration only |
| Frontend | Production build in `oidc` mode with an OIDC client | **Not implemented** |

## Environments

| Environment | `ASPNETCORE_ENVIRONMENT` | Authentication | Integrations | Data |
|---|---|---|---|---|
| Local | Development | `dotnet user-jwts` | Synthetic | Synthetic seed |
| Automated tests | Testing | Per-run HMAC test key | Synthetic | Testcontainers / LocalDB, per-test data |
| Shared test / UAT (planned) | Staging | Bank IdP (test tenant) | Real test endpoints | Masked or synthetic only |
| Production (planned) | Production | Bank IdP | Real | Real |

See also `docs/08-devops/docker-architecture.md`, `docs/08-devops/ci-cd.md` and
`docs/08-devops/deployment-guide.md`.
