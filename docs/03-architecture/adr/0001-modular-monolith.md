# ADR-0001: Modular monolith with Clean Architecture modules

- Status: Accepted
- Date: 2026-12-15

## Context

The platform will cover several banking capabilities: Account Management first, then Customer Management, Fund Transfer, Payments, Loans, Cards and Notifications. The team is small, the domain boundaries are still being learned, and the regulated environment favours a small operational footprint: few deployables, one database to back up, audit and secure. Some modules (transfers, ledger) may later need to scale or be released independently.

## Decision

Build one deployable ASP.NET Core host (`backend/src/Host/BankingPlatform.Api`) that composes independent modules.

- Each module is split into `Domain`, `Application`, `Contracts`, `Infrastructure` and `Presentation` projects under `backend/src/Modules/<Module>/`. Dependencies point inward: Domain depends on nothing but `BuildingBlocks.Domain`.
- A module implements `IModule` (`Name`, `ApplicationAssemblies`, `Register`). The host lists modules explicitly in `Configuration/ModuleCatalog.cs`. There is no assembly scanning, so the composition is reviewable.
- Modules talk to each other only through their `*.Contracts` project: a synchronous module API (e.g. `IAccountModuleApi`) or integration events. Domain, Application and Infrastructure types never cross a module boundary.
- Cross-cutting code lives in `backend/src/BuildingBlocks` (abstractions, no infrastructure decisions) and `backend/src/Platform` (persistence, messaging, identity, audit, observability). Neither may reference a module.
- These rules are enforced by `backend/tests/Architecture.Tests`, through the project-reference graph and NetArchTest assembly rules. They are not left to convention.

## Alternatives considered

| Option | Why rejected |
|---|---|
| Microservices from day one | Distributed transactions, network failure modes, per-service pipelines and infrastructure before the boundaries are proven. The brief forbids unnecessary microservices. |
| Traditional layered monolith (one Domain/Application/Infrastructure for everything) | Nothing stops modules from coupling, which makes a later extraction expensive. |
| Vertical slices without module projects | Lighter, but boundaries can only be enforced by namespace rules, which are weaker than project references. |

## Consequences

Positive
- One process to run, debug, deploy and secure, with in-process calls and no network hops between modules.
- Boundaries are compile-time project references and are checked in CI, so a module can later be extracted along its `Contracts` seam.
- Each module owns its data (ADR-0002) and its events (ADR-0004), which is the precondition for extraction.

Negative
- All modules share one release cadence and one runtime: a fault such as memory exhaustion affects every module.
- More projects per module, and therefore more ceremony for small features.
- The discipline depends on the architecture tests staying green and comprehensive.

## Follow-ups and revisit triggers

- Revisit extraction for a module when it needs independent scaling, a different release cadence, or a different availability or compliance tier.
- Placeholder modules (`backend/src/Modules/*/README.md`) must follow the same five-project layout when implemented.
