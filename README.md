# Banking Platform

A modular-monolith banking platform, split into two independent applications:

| Folder | What it is | Stack |
|---|---|---|
| [`backend/`](backend/README.md) | REST API: class-library modules, Clean Architecture, **MediatR CQRS** | ASP.NET Core (.NET 10), EF Core, SQL Server (one schema per module) |
| [`frontend/`](frontend/README.md) | Web UI: **React modular architecture** (one folder per feature module) | React 19, TypeScript, Vite, React Router, TanStack Query |

Both are organised by the same business modules: `backend/src/Modules/AccountManagement` ↔
`frontend/src/modules/account-management`.

**Transaction Management** (deposits, withdrawals, own-account transfers, history, reversals, limits) owns the
double-entry ledger and all balances: see [its architecture](docs/03-architecture/transaction-management.md).

**Customer Management** (profiles, onboarding applications, simulated KYC with encrypted documents, joint holders,
audit history): see [its architecture](docs/03-architecture/customer-management.md).

Account Management:
- Exposed: open an account (pending approval), list accounts in your scope, get one account, read its balance (from the Transaction Management ledger).
- UI: accounts dashboard (list, status filter, paging) behind development-token sign-in.
- Domain-only: the lifecycle rules (activate with maker-checker, reject, freeze, unfreeze, close) have no use cases or endpoints yet.
- Not implemented: Payment, Loan, Card and Notification. These are placeholders and documentation only.
- No real banking integrations.

## Repository layout

```text
.
├── backend/                 .NET solution (run dotnet commands from here)
│   ├── BankingPlatform.sln
│   ├── src/
│   │   ├── BuildingBlocks/  shared kernel: domain base types, CQRS abstractions, pipeline behaviours, outbox
│   │   ├── Platform/        persistence, messaging, identity and access, audit, observability
│   │   ├── Modules/         AccountManagement (Domain, Application, Contracts, Infrastructure, Presentation)
│   │   └── Host/            BankingPlatform.Api — the single deployable host
│   ├── tests/               domain, application, platform, architecture, integration and API tests
│   └── database/            generated idempotent migration scripts
├── frontend/                React app (run npm commands from here)
│   └── src/
│       ├── app/             composition root: providers, router, layouts, module registry
│       ├── core/            auth, API client, config, navigation, notifications, errors
│       ├── shared/          business-agnostic components and helpers
│       └── modules/         account-management (api, hooks, components, pages, types)
├── docs/                    architecture, requirements, database, API, security, testing, DevOps, ADRs
├── infrastructure/          container and CI/CD notes
├── .github/                 CI workflows, Dependabot
└── docker-compose.yml       local stack: SQL Server + API + UI
```

## Prerequisites

- .NET SDK 10.0.100 or later in the 10.0 band (`backend/global.json`). Use runtime **10.0.16 or later**; earlier 10.0 runtimes are affected by CVE-2026-128145.
- Node.js 24 LTS (`frontend/.nvmrc`); Node 22.22+ also works. Odd-numbered releases such as Node 23 are unsupported.
- SQL Server 2022: LocalDB (Windows), the `sqlserver` service in `docker-compose.yml`, or any reachable instance.
- Docker (optional). Needed for the compose stack and for Testcontainers-based tests when no `BANKING_TEST_SQLSERVER` is set.

## Quick start

```bash
# 1. API (see backend/README.md for user-secrets and development tokens)
cd backend
dotnet tool restore
dotnet run --project src/Host/BankingPlatform.Api --launch-profile http     # http://localhost:5080

# 2. UI (second terminal)
cd frontend
npm ci
npm run dev                                                                 # http://localhost:4200
```

The UI dev server proxies `/api` and `/health` to the API. Sign in with a token from
`dotnet user-jwts create --project src/Host/BankingPlatform.Api --name dev-teller --role Teller` (run in `backend/`).
The token is kept in sessionStorage for the browser session only. Production builds use `oidc` mode, which is not
implemented yet, so production builds cannot sign in until the OIDC integration is added.

## Docker

```bash
cp .env.example .env      # set MSSQL_SA_PASSWORD and API_USER_SECRETS_DIR
docker compose up -d sqlserver            # 127.0.0.1:14333
docker compose up -d --build              # full stack: API on :5080, UI on :8081
```

The compose stack is for local development only: it uses `sa` and the Development environment. See
[docs/08-devops/docker-architecture.md](docs/08-devops/docker-architecture.md).

## Test

```bash
(cd backend  && dotnet test --solution BankingPlatform.sln)
(cd frontend && npm run lint && npm run test:ci && npm run build)
```

## Documentation

Start with [docs/README.md](docs/README.md). Architectural decisions are in [docs/03-architecture/adr](docs/03-architecture/adr/README.md).
