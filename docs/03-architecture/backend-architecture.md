# Backend architecture

Runtime: .NET 10 (`net10.0`), ASP.NET Core 10, EF Core 10 on SQL Server. Solution: `backend/BankingPlatform.sln` (all backend paths below are under `backend/`).
Build settings are centralised: `Directory.Build.props` (nullable, implicit usings, latest analyzers, warnings as
errors, XML docs, NuGet audit) and `Directory.Packages.props` (central package management with transitive pinning).

## Layers (Clean Architecture per module)

```mermaid
flowchart TB
    P["Presentation<br/>AccountsController (HTTP ↔ MediatR only)"] --> A
    I["Infrastructure<br/>DbContext, repositories, adapters, IModule"] --> A
    A["Application<br/>commands, queries, handlers, validators,<br/>ports, permissions, DTOs"] --> D
    A --> C["Contracts<br/>integration events, module API"]
    D["Domain<br/>BankAccount, value objects, domain events"]
```

Dependencies point inward. Ports (interfaces such as `IBankAccountRepository`, `IAccountQueries`,
`ICustomerEligibilityService`, `IAccountBalanceProvider`, `IAccountNumberGenerator`) are declared in Application and
implemented in Infrastructure. The rules are enforced by `backend/tests/Architecture.Tests`
(see [modular-monolith-design.md](modular-monolith-design.md#enforced-rules)).

## CQRS conventions

| Concept | Convention |
|---|---|
| Dispatcher | MediatR 12.5.0 (last Apache-2.0 version; [ADR-0003](adr/0003-mediatr-12-licensing.md)) |
| Command | `record XxxCommand(...) : ICommand<TResult>` (or `ICommand`). Changes state. Audited. |
| Query | `record XxxQuery(...) : IQuery<TResult>`. No side effects. Read through `IAccountQueries`-style read services with `AsNoTracking`. |
| Permission | Mandatory `[RequiresPermission(SomePermissions.X)]` on every command and query. Missing attribute = request rejected at run time and architecture test failure at build time. |
| Validation | One `AbstractValidator<TRequest>` per request that has input, in the same folder. Format/shape only; business rules belong to the domain. |
| Handler | `internal sealed class XxxHandler : IRequestHandler<...>` in the same folder. Loads aggregates through repositories, calls domain methods, saves through the module's unit of work. |
| Folder layout | `Features/{Aggregate}/{Commands|Queries}/{UseCase}/` containing request, validator, handler |
| Identity of the actor | Always `ICurrentUser.SubjectId`; requests never carry "requestedBy"/"role"/"branch scope" fields |
| Results | DTO records from `Application/DTOs`; never domain entities. Account numbers in list results are masked. |
| Errors | Throw `NotFoundException`, `ForbiddenAccessException`, `ConflictException(code)`, `DependencyUnavailableException` (Application) or `DomainException(code)` (Domain); the host maps them to ProblemDetails |
| Paging | `Paging.DefaultPageSize` 20, `Paging.MaxPageSize` 100; `PagedResult<T>` |
| Time | `TimeProvider` injected; domain methods receive `DateTimeOffset nowUtc` (UTC enforced by `Guard.Utc`) |

Implemented requests:

| Request | Type | Permission | Endpoint |
|---|---|---|---|
| `CreateAccountCommand` | Command | `accounts.create` | `POST /api/v1/accounts` |
| `GetAccountsQuery` | Query | `accounts.read` | `GET /api/v1/accounts` |
| `GetAccountByIdQuery` | Query | `accounts.read` | `GET /api/v1/accounts/{accountId}` |
| `GetAccountBalanceQuery` | Query | `accounts.balance.read` | `GET /api/v1/accounts/{accountId}/balance` |

`GET /api/v1/me` (`MeController` in the host) is not a MediatR request; it reports the caller's subject, recognised
roles, effective permissions and access scope for the UI.

## Pipeline behaviours

Order: **Logging → Performance → Audit → Authorization → Validation → handler**. Details and the rationale for the
order are in [LLD.md](LLD.md#2-mediatr-pipeline).

## Error model

`GlobalExceptionHandler` (`Host/BankingPlatform.Api/Middleware`) maps exceptions to RFC 9457 ProblemDetails. Every
problem has `code`, `traceId` and, when present, `correlationId`. `instance` is removed.

| Exception | Status | `code` |
|---|---|---|
| `ValidationException` (FluentValidation) | 400 | `validation_failed` with `errors` |
| `ForbiddenAccessException` | 403 | `forbidden` |
| `NotFoundException` | 404 | `not_found` |
| `ConflictException` | 409 | exception's code (e.g. concurrency) |
| `DomainException` | 422 | domain error code (e.g. `account.customer_not_eligible`) |
| `DependencyUnavailableException` | 503 | `dependency_unavailable` |
| anything else | 500 | `internal_error` (generic message only) |

Authentication failures (401) and rate limiting (429, code `rate_limited`, with `Retry-After`) are produced by the framework middleware and also use
ProblemDetails.

## Persistence

- One SQL Server database; one `DbContext` and schema per module (`account`) plus platform contexts (`identity`,
  `audit`). Migration history tables live in the owning schema. See [ADR-0002](adr/0002-schema-per-module-dbcontexts.md)
  and `docs/04-database/`.
- Module contexts derive from `ModuleDbContext` (default schema, `OutboxMessages`, `PlatformConventions`:
  `decimal(19,4)`, `datetimeoffset(7)`).
- `AddModuleDbContext<T>` configures SQL Server with retry on failure, command timeout, migrations assembly and
  history table, registers a readiness health check and records the context for `DatabaseMigrator`.
- Start-up fails with an actionable message when `ConnectionStrings:BankingPlatform` is missing.
- Migrations on start-up are a development convenience (`Database:ApplyMigrationsOnStartup`); production should apply
  the idempotent scripts in `backend/database/scripts/` with a deployment principal.

## Dependency injection

- `ValidateScopes` and `ValidateOnBuild` are on in every environment, so a missing registration or captive
  dependency fails start-up rather than the first request.
- Platform registrations are idempotent (`TryAdd*`) where a module may also call them.
- Modules register their own services in `IModule.Register`; MediatR handlers of all enabled modules are registered
  once by the host (`AddApplicationPipeline`).

## Security-relevant host configuration

| Setting | Value |
|---|---|
| Kestrel `Server` header | removed |
| HSTS | 365 days, include subdomains (non-Development) |
| HTTPS redirection | on (logs a warning when no HTTPS port is known, e.g. the `http` launch profile) |
| Security headers | `SecurityHeadersMiddleware` |
| CORS | policy `ui`, explicit origins from `Cors:AllowedOrigins`, explicit methods and headers |
| Forwarded headers | `X-Forwarded-For`, `X-Forwarded-Proto`; trusted proxies must be configured per environment |
| Rate limiting | partitioned fixed window per subject or IP |

See `docs/06-security/` for the threat model and authorization matrix.

## Known limitations (backend)

- Lifecycle use cases (activate, reject, freeze, unfreeze, close) exist only in the domain model.
- No idempotency keys on `POST`; a retried request creates a second account.
- The audit write is not in the same transaction as the business change.
- `OutboxProcessor<T>` assumes one API instance.
- No integration event handlers exist yet; published events have no subscribers.
