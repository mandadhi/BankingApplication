# Project overview

## Purpose

Banking Platform is the bank's internal platform for managing retail banking products. It is built as a
**modular monolith**: one deployable ASP.NET Core API (`backend/`) and one React web application (`frontend/`), divided internally into
business modules with enforced boundaries. Each module could later be extracted into its own service if there is a
proven need.

This repository contains the **initialization**: the architecture, the shared building blocks, the platform services
(identity and access scope, audit, persistence, messaging, observability), and the first business module,
**Account Management**, in a deliberately limited first slice.

## What exists today

| Area | State |
|---|---|
| Backend host (`backend/src/Host/BankingPlatform.Api`) | Implemented. .NET 10, versioned REST API, ProblemDetails errors, health endpoints, rate limiting, security headers, OpenAPI in Development. |
| Building blocks (`backend/src/BuildingBlocks`) | Implemented. DDD base types, CQRS abstractions (MediatR 12.5), pipeline behaviours (logging, performance, audit, authorization, validation), transactional outbox. |
| Platform services (`backend/src/Platform`) | Implemented. JWT bearer authentication, permission evaluation, bank-owned access profiles (`identity` schema), audit trail (`audit` schema), outbox processor with in-memory event bus, Serilog and OpenTelemetry. |
| Account Management module | **Partly implemented.** Open an account request, list accounts, get an account, read a balance (through an adapter). The full lifecycle (approve, reject, freeze, unfreeze, close) exists in the domain model only. See [scope](scope.md). |
| React application (`frontend`) | Implemented foundation: modular structure (feature modules), shell layout, navigation built from modules, development-token sign-in, route guards, API client with error handling, accounts dashboard (read-only). OIDC sign-in is **not** implemented. |
| Transaction Management module | Implemented. Double-entry ledger, balances, deposits, withdrawals, own-account transfers, reversals, limits. See [architecture](../03-architecture/transaction-management.md). |
| Other modules (Payment, Loan, Card, Notification) | **Not implemented.** README placeholders under `backend/src/Modules/*` and `frontend/src/modules/*` only. |
| Database | SQL Server, one schema per module (for example `account`, `transactions`, `transfer`), EF Core migrations plus generated idempotent scripts in `backend/database/scripts`. |
| Quality and DevOps | Unit, integration, API and architecture tests; GitHub Actions CI; Dockerfiles; local docker-compose stack. No deployment pipeline. |

## High-level structure

```mermaid
flowchart LR
    UI["React UI<br/>frontend"] -->|HTTPS + Bearer JWT| API
    subgraph API["BankingPlatform.Api (single process)"]
        direction TB
        Host["Host: middleware, controllers registration, module catalog"]
        AM["Account Management module<br/>Domain · Application · Infrastructure · Presentation · Contracts"]
        PL["Platform: Identity · Audit · Persistence · Messaging · Observability"]
        BB["Building blocks"]
        Host --> AM
        Host --> PL
        AM --> BB
        PL --> BB
    end
    API --> DB[("SQL Server<br/>schemas: identity, audit, account")]
    IdP["Identity provider<br/>(production: external OIDC, not yet integrated)"] -.->|issues tokens| UI
```

## Key design choices

- Modular monolith with Clean Architecture layers per module: [ADR-0001](../03-architecture/adr/0001-modular-monolith.md).
- Schema per module, one `DbContext` per module: [ADR-0002](../03-architecture/adr/0002-schema-per-module-dbcontexts.md).
- MediatR pinned to 12.5.0 (last Apache-2.0 release): [ADR-0003](../03-architecture/adr/0003-mediatr-12-licensing.md).
- Transactional outbox and in-memory event bus: [ADR-0004](../03-architecture/adr/0004-transactional-outbox-in-memory-bus.md).
- External identity provider for authentication; bank-owned access profiles for data scope: [ADR-0005](../03-architecture/adr/0005-identity-and-access-scope.md).
- Fail-closed integration adapters: [ADR-0009](../03-architecture/adr/0009-synthetic-adapters-fail-closed.md).

All decisions: [ADR index](../03-architecture/adr/README.md).

## Where to go next

| You want to… | Read |
|---|---|
| Know what is in and out of scope | [scope.md](scope.md) |
| Understand terminology | [glossary.md](glossary.md) |
| See business and functional requirements | [BRD](../02-requirements/BRD.md), [FRD](../02-requirements/FRD.md) |
| Understand the architecture | [architecture overview](../03-architecture/architecture-overview.md), [modular monolith design](../03-architecture/modular-monolith-design.md) |
| Review security | [security architecture](../06-security/security-architecture.md), [threat model](../06-security/threat-model.md), [authorization matrix](../06-security/authorization-matrix.md) |
| Contribute code | [coding standards](../09-development/coding-standards.md), [contribution guide](../09-development/contribution-guide.md) |
| Run it locally | Root `README.md` and [deployment guide](../08-devops/deployment-guide.md) |
