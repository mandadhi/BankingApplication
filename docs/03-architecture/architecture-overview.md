# Architecture overview

> Status legend used across these documents: **Implemented** (code exists, is tested), **Partial** (some layers exist),
> **Planned** (documented only; no code).

The Banking Platform is a **modular monolith**: one ASP.NET Core process (`BankingPlatform.Api`) hosts independent
business modules that share a process, a SQL Server database (one schema per module) and a set of platform services,
but not each other's code or tables. A React single-page application (`frontend`) is the
staff and customer user interface.

Account Management is the first and only implemented module. Customer, Fund Transfer, Payment and Loan modules exist as
README placeholders (`backend/src/Modules/*/README.md`). Card and Notification are named as future modules but have no folder.

## Reading guide

| Document | Read it for |
|---|---|
| [HLD.md](HLD.md) | System context, containers, cross-cutting concerns |
| [LLD.md](LLD.md) | Request pipeline, classes, sequence diagrams, data flow |
| [modular-monolith-design.md](modular-monolith-design.md) | Module anatomy, enforced boundaries, **adding a module** |
| [backend-architecture.md](backend-architecture.md) | .NET solution layout, layers, CQRS conventions, error model |
| [frontend-architecture.md](frontend-architecture.md) | React modular structure, auth flow, module registration |
| [module-communication.md](module-communication.md) | Contracts, module APIs, integration events, outbox |
| [deployment-architecture.md](deployment-architecture.md) | Local stack (implemented) and target production topology (design) |
| [adr/README.md](adr/README.md) | Architecture decision records |

## System at a glance

```mermaid
flowchart LR
    staff([Bank staff]) --> ui
    cust([Customer]) --> ui
    ui["React SPA<br/>frontend"] -- "HTTPS /api/v1 + Bearer JWT" --> api
    idp["Identity provider<br/>(OIDC, planned)<br/>dev: dotnet user-jwts"] -. issues tokens .-> ui
    idp -. signing keys .-> api
    subgraph api["BankingPlatform.Api (single process)"]
        direction TB
        am["Account Management module"]
        plat["Platform: Identity, Audit, Messaging,<br/>Persistence, Observability"]
        future["Customer / Transfer / Payment / Loan<br/>(planned)"]:::planned
    end
    api --> db[("SQL Server<br/>schemas: identity, audit, account")]
    api -. "OTLP (optional)" .-> otel["OpenTelemetry collector"]
    classDef planned stroke-dasharray: 5 5,color:#777;
```

## Key decisions

| Decision | Summary | ADR |
|---|---|---|
| Modular monolith | One deployable, strict module boundaries enforced by tests | [0001](adr/0001-modular-monolith.md) |
| Schema per module | One `DbContext`, schema and migration history per module | [0002](adr/0002-schema-per-module-dbcontexts.md) |
| MediatR 12.5 | CQRS dispatcher pinned to the last Apache-2.0 release | [0003](adr/0003-mediatr-12-licensing.md) |
| Outbox + in-memory bus | Integration events written atomically, published in-process | [0004](adr/0004-transactional-outbox-in-memory-bus.md) |
| Identity and scope | External IdP for authentication; bank-owned access profiles for data scope | [0005](adr/0005-identity-and-access-scope.md) |
| Dependency licensing | Only permissive licences; commercial packages excluded | [0006](adr/0006-third-party-dependencies-and-licensing.md) |
| Testing stack | xUnit v3 on Microsoft.Testing.Platform, Shouldly, NSubstitute, Testcontainers | [0007](adr/0007-testing-stack.md) |
| No AutoMapper | Hand-written projections | [0008](adr/0008-no-automapper-hand-written-projections.md) |
| Synthetic adapters fail closed | Fake integrations only in Development/Testing | [0009](adr/0009-synthetic-adapters-fail-closed.md) |

## What is implemented today

| Capability | Status |
|---|---|
| Module host, explicit module catalogue, schema-per-module persistence, migrations | Implemented |
| JWT bearer authentication (dev: `dotnet user-jwts`; other environments require an OIDC authority) | Implemented |
| Permission-based authorization in the MediatR pipeline + data scope from `identity.UserAccessProfiles` | Implemented |
| Audit trail (`audit.AuditEntries`) for commands and denied requests | Implemented |
| Transactional outbox + in-memory event bus | Implemented (no subscribers exist yet) |
| Accounts: open (create), list, get by id, synthetic balance | Implemented |
| Accounts: activate, reject, freeze, unfreeze, close | **Domain model only**: no commands, handlers or endpoints |
| React shell, development-token sign-in, accounts dashboard | Implemented |
| Frontend OIDC sign-in | **Planned** (production build refuses development tokens and has no OIDC client yet) |
| Real customer verification and core-banking balance integration | **Planned** (adapters default to `Unavailable` → HTTP 503) |
| Production deployment (orchestrator, gateway, secrets store) | **Target design** only; local `docker-compose.yml` exists |
