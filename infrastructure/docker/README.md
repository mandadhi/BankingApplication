# Containers

| Image | Dockerfile | Base | Notes |
|---|---|---|---|
| API | `backend/src/Host/BankingPlatform.Api/Dockerfile` (context: `backend/`) | `mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra` | Distroless, non-root (UID 1654), port 8080. `-extra` is required: SqlClient needs ICU. |
| UI | `frontend/Dockerfile` (context: that folder) | `nginxinc/nginx-unprivileged:stable-alpine` | Non-root, port 8080, SPA fallback, `/api` proxied to `api:8080`, security headers in `nginx/default.conf`. |
| SQL Server | `docker-compose.yml` | `mcr.microsoft.com/mssql/server:2022-latest` | Developer edition, local only, bound to 127.0.0.1. |

`docker-compose.yml` at the repository root is the **local development** stack. See
[docs/08-devops/docker-architecture.md](../../docs/08-devops/docker-architecture.md).
