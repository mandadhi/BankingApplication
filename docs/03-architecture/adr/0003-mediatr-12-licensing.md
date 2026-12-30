# ADR-0003: Pin MediatR to 12.5.0 (last Apache-2.0 release)

- Status: Accepted
- Date: 2026-12-15

## Context

The application layer uses CQRS with a request/handler dispatcher and a pipeline of cross-cutting behaviours: logging, performance, audit, authorization, then validation. MediatR is the de-facto library for this in .NET. From version 13 it is distributed under a commercial licence. 12.5.0 is the last release under Apache-2.0. No commercial licence has been approved for this project.

## Decision

- Use MediatR **12.5.0**, pinned centrally in `Directory.Packages.props` with a comment explaining why.
- Dependabot ignores semver-major updates of MediatR (`.github/dependabot.yml`), so an upgrade cannot arrive unreviewed.
- Keep MediatR behind the platform's own abstractions where practical (`ICommand<T>`, `IQuery<T>`, `RequiresPermissionAttribute`, behaviours in `BuildingBlocks.Application`) to limit the cost of replacing it.

## Alternatives considered

| Option | Why rejected (for now) |
|---|---|
| MediatR 13+ with a commercial licence | Needs procurement and legal approval; not justified at initialization. |
| `Mediator` (source-generated, MIT) | A good candidate, but a different API and pipeline model. Deferred to avoid churn during initialization. |
| In-house dispatcher | Small amount of code, but it would have to be maintained and tested in-house. Reconsider if replacement becomes necessary. |
| No dispatcher (handlers injected directly) | Loses the uniform pipeline that enforces authorization and validation on every request. |

## Consequences

Positive
- No licence cost or legal risk. The API is familiar to most .NET developers.

Negative
- The 12.x line receives no feature work and may receive no security fixes. NuGetAudit (ADR-0006) flags any advisory against it.
- A forced replacement later touches every handler registration and behaviour.

## Follow-ups and revisit triggers

Revisit if any of the following happens:
- a security advisory is published against 12.5.0;
- 12.x becomes incompatible with a future .NET release;
- the organisation approves the commercial licence.

The options then are, in order: buy the licence, migrate to `Mediator` (source generator), or write an in-house dispatcher.
