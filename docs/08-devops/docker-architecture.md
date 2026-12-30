# Docker architecture

Audience: engineers and platform engineers. Target-state hosting is described in
[deployment-architecture.md](../03-architecture/deployment-architecture.md).

> **Verification status.** Docker is **not installed** on the machine where the repository was initialized, so the
> images and the compose stack have **not been built or run locally**. The CI workflow builds both images and runs
> `docker compose config` (see [ci-cd.md](ci-cd.md)). Treat the first local `docker compose up` as a verification step.

## Images

| Image | Dockerfile / build context | Base images | Runtime user | Port |
|---|---|---|---|---|
| API | `backend/src/Host/BankingPlatform.Api/Dockerfile`, context = `backend/` | build: `mcr.microsoft.com/dotnet/sdk:10.0`; runtime: `mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra` | `$APP_UID` (1654, non-root) | 8080 |
| UI | `frontend/Dockerfile`, context = that folder | build: `node:24-alpine`; runtime: `nginxinc/nginx-unprivileged:stable-alpine` | 101 (non-root) | 8080 |
| SQL Server | compose only | `mcr.microsoft.com/mssql/server:2022-latest` (Developer edition) | image default | 1433 |

### API image

- Multi-stage. The build stage copies `global.json`, `Directory.Build.props`, `Directory.Packages.props` and `.editorconfig`, then `backend/src/`, and runs
  `dotnet restore` and `dotnet publish -c Release` for the host project only. Tests are not part of the image.
  Restore runs NuGetAudit, so a newly disclosed vulnerable package fails the image build.
- Runtime is **chiseled** (distroless Ubuntu): no shell, no package manager, non-root by default.
- The `-extra` variant is **required**: it contains ICU. `Microsoft.Data.SqlClient` does not support
  .NET invariant-globalization mode ("Globalization Invariant Mode is not supported"), so the plain chiseled image
  would fail at the first database call.
- No secrets or `appsettings.*.local.json` are copied. `backend/.dockerignore` excludes `bin/`, `obj/`, `tests/`,
  `database/`, `.env*` and `secrets.json`.
- There is no container `HEALTHCHECK`: the chiseled image has no shell or curl. Orchestrators should probe
  `GET /health/live` (liveness) and `GET /health/ready` (readiness, includes the three database checks).

### UI image

- `npm ci` followed by `tsc -b` and `vite build --mode ${BUILD_MODE}`. The default is `production`, which uses OIDC mode and refuses
  development tokens. docker-compose passes `development` so the local stack accepts development tokens.
- nginx (`nginx/default.conf`):
  - serves the SPA with an `index.html` fallback;
  - **proxies `/api/` and `/health/` to `http://api:8080`**, so the browser talks to one origin and no CORS is needed;
  - sends security headers: a strict CSP (`script-src 'self'`, `frame-ancestors 'none'`), `X-Content-Type-Options`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer` and `Permissions-Policy`;
  - marks hashed bundles immutable and sets `index.html` to `no-store`.
- The Vite build emits only external module scripts and stylesheets (no inline scripts or `onload` handlers), so it
  works under the strict CSP.

## Local development stack (`docker-compose.yml`)

```mermaid
flowchart LR
    Browser -->|"http://localhost:8081"| UI["ui (nginx :8080)"]
    UI -->|"/api, /health"| API["api (ASP.NET Core :8080)"]
    Dev["dotnet run / curl"] -->|"http://localhost:5080"| API
    API -->|"TDS sqlserver:1433"| SQL[("sqlserver\nSQL Server 2022")]
    Tools["SSMS / sqlcmd"] -->|"127.0.0.1:14333"| SQL
    Secrets["Host user-secrets folder\n(dev JWT signing key)"] -.->|"read-only bind mount"| API
```

| Service | Host port (loopback only) | Notes |
|---|---|---|
| `sqlserver` | `127.0.0.1:${SQLSERVER_PORT:-14333}` → 1433 | Data in named volume `sqlserver-data`. Health check uses `/opt/mssql-tools18/bin/sqlcmd -C`. |
| `api` | `127.0.0.1:5080` → 8080 | `ASPNETCORE_ENVIRONMENT=Development`: migrations and synthetic seed on startup, synthetic adapters, OpenAPI/Scalar enabled. Starts after SQL Server is healthy. |
| `ui` | `127.0.0.1:8081` → 8080 | Built with Vite `--mode development` (`frontend/.env.development`). |

All ports bind to `127.0.0.1`, so nothing is exposed to the local network.

### Configuration and secrets

1. `cp .env.example .env` (`.env` is git-ignored) and fill in:
   - `MSSQL_SA_PASSWORD`: a local-only password meeting SQL Server complexity rules. Compose refuses to start
     without it (`${MSSQL_SA_PASSWORD:?}`).
   - `API_USER_SECRETS_DIR`: the folder holding **this project's** user secrets:
     - Windows: `C:/Users/<you>/AppData/Roaming/Microsoft/UserSecrets/banking-platform-api-6c1f0f3e`
     - Linux/macOS: `~/.microsoft/usersecrets/banking-platform-api-6c1f0f3e`
2. Create the development JWT signing key and tokens on the host with
   `dotnet user-jwts create --project backend/src/Host/BankingPlatform.Api ...` (see the deployment guide). The key is stored
   in that user-secrets folder. Compose mounts **only this project's folder, read-only**, at
   `/home/app/.microsoft/usersecrets/banking-platform-api-6c1f0f3e`, and sets `HOME=/home/app`, so the configuration
   system loads it in the Development environment. Tokens created on the host are therefore valid against the container.
   If the folder is empty or missing, the API starts but every authenticated request returns 401.
3. The API connects as **`sa`**. This is acceptable **only** for the throwaway local container. All other environments
   use the least-privilege principal from `backend/database/scripts/90-least-privilege-app-user.sql`.
4. Environment variables override user secrets, so a connection string kept in user-secrets for LocalDB does not
   leak into the container configuration.

### Commands

```bash
cp .env.example .env              # then edit .env
docker compose up -d sqlserver    # SQL Server only (e.g. for `dotnet run` or tests via BANKING_TEST_SQLSERVER)
docker compose up --build         # full stack: UI http://localhost:8081, API http://localhost:5080
docker compose down               # stop (keeps data volume)
docker compose down -v            # stop and delete the database volume
```

Connection string for running the API or tests from the host against the container:
`Server=127.0.0.1,14333;Database=BankingPlatform;User Id=sa;Password=<from .env>;Encrypt=True;TrustServerCertificate=True`.
Store it in user secrets (`dotnet user-secrets set "ConnectionStrings:BankingPlatform" "..." --project backend/src/Host/BankingPlatform.Api`)
or an environment variable. Never put it in `appsettings*.json`.

### Known limitations of the local stack

- `TrustServerCertificate=True` is used because the container has a self-signed certificate. Do not use it elsewhere.
- The API in the container listens on HTTP only, so `UseHttpsRedirection` logs that it cannot determine the HTTPS port.
  TLS terminates at the ingress in real environments.
- Forwarded headers from nginx are not trusted, because no known proxies are configured. Rate-limit partitions for anonymous
  callers therefore use the nginx container address. This is harmless locally; it must be configured for real deployments.
- Images use floating tags (`10.0`, `2022-latest`, `stable-alpine`, `24-alpine`). Dependabot proposes base-image
  updates; pin digests for release builds.
