# High-level design

## 1. Context (C4 level 1)

```mermaid
flowchart TB
    staff([Bank staff<br/>BankAdmin, BranchManager, Teller, Auditor])
    customer([Retail customer<br/>Customer role])
    subgraph boundary["Banking Platform"]
        sys["Banking Platform<br/>(SPA + API)"]
    end
    idp["Bank identity provider (OIDC)<br/>Planned. Development uses dotnet user-jwts"]
    cbs["Core banking / ledger<br/>Planned integration (balance)"]
    crm["Customer master / KYC<br/>Customer Management module"]
    otel["Observability backend<br/>(any OTLP receiver)"]

    staff --> sys
    customer --> sys
    sys -. validates tokens from .-> idp
    sys -. "balance (synthetic in dev)" .-> cbs
    sys -. "eligibility (synthetic in dev)" .-> crm
    sys -. traces, metrics .-> otel
```

No real banking integration exists. The balance and customer-eligibility ports are served by synthetic adapters in
Development/Testing and by `Unavailable` adapters (HTTP 503) everywhere else; see
[ADR-0009](adr/0009-synthetic-adapters-fail-closed.md).

## 2. Containers (C4 level 2)

```mermaid
flowchart LR
    browser["Browser"] --> spa
    subgraph edge["Same origin"]
        spa["React SPA<br/>static files (nginx in containers,<br/>Vite dev server in development)"]
        proxy["/api, /health proxy<br/>(nginx or Vite dev proxy)"]
    end
    spa --> proxy --> api
    api["BankingPlatform.Api<br/>ASP.NET Core 10, .NET 10<br/>controllers + MediatR + EF Core"]
    api --> sql[("SQL Server 2022<br/>one database<br/>schemas: identity, audit, account")]
    api -. OTLP when OTEL_EXPORTER_OTLP_ENDPOINT set .-> collector["OTel collector"]
```

| Container | Technology | Responsibility |
|---|---|---|
| SPA | React 19 + TypeScript, Vite, React Router, TanStack Query; feature modules | Staff/customer UI; never makes authorization decisions on its own |
| API | ASP.NET Core 10, MediatR 12.5, EF Core 10, FluentValidation, Serilog, OpenTelemetry | All business rules, authorization, persistence, audit, event publishing |
| Database | SQL Server 2022 (LocalDB acceptable for development) | Module-owned schemas, outbox tables, audit trail, access profiles |

## 3. Components inside the API

```mermaid
flowchart TB
    subgraph host["Host: BankingPlatform.Api"]
        mw["Middleware: forwarded headers → correlation id → exception handler →<br/>HSTS/HTTPS → security headers → CORS → authentication → rate limiter → authorization"]
        catalog["ModuleCatalog (explicit list)"]
        me["MeController (/api/v1/me)"]
    end
    subgraph platform["Platform"]
        ident["Identity<br/>JwtBearer, CurrentUser,<br/>PermissionEvaluator, IdentityAccessDbContext"]
        audit["Audit<br/>DatabaseAuditTrail, AuditDbContext"]
        msg["Messaging<br/>IEventBus (InMemoryEventBus),<br/>OutboxProcessor&lt;T&gt;, IntegrationEventTypeRegistry"]
        pers["Persistence<br/>AddModuleDbContext, DatabaseMigrator"]
        obs["Observability<br/>Serilog, OpenTelemetry, CorrelationIdMiddleware"]
    end
    subgraph bb["BuildingBlocks"]
        bbapp["Application: pipeline behaviours,<br/>ICurrentUser, RequiresPermission, IModule"]
        bbdom["Domain: AggregateRoot, DomainEvent"]
        bbinfra["Infrastructure: ModuleDbContext,<br/>OutboxMessage, DomainEventsToOutboxInterceptor"]
        bbcon["Contracts: IIntegrationEvent"]
    end
    subgraph am["Module: AccountManagement"]
        pres["Presentation: AccountsController"]
        app["Application: commands, queries, policies"]
        dom["Domain: BankAccount aggregate"]
        infra["Infrastructure: AccountManagementDbContext,<br/>repositories, adapters, AccountManagementModule"]
        con["Contracts: IAccountModuleApi, integration events"]
    end
    catalog --> infra
    host --> platform
    pres --> app --> dom
    infra --> app
    app --> con
```

## 4. Cross-cutting concerns

| Concern | Design | Where |
|---|---|---|
| Authentication | JWT bearer, `MapInboundClaims=false`, `sub` as name claim, role claim `role`. Fallback policy requires an authenticated user on every endpoint not marked anonymous. Outside Development/Testing, start-up fails unless `Authentication:Schemes:Bearer:Authority` is set. | `Banking.Platform.Identity/IdentityRegistration.cs` |
| Authorization (function) | Every MediatR request must carry `[RequiresPermission]`; `AuthorizationBehavior` rejects requests without it. Role → permission grants are contributed by modules through `IModulePermissionProvider`. | `BuildingBlocks.Application/Behaviors/AuthorizationBehavior.cs` |
| Authorization (data) | `UserAccessScope` loaded from `identity.UserAccessProfiles`, never from token claims or request input. Global roles (BankAdmin, Auditor) see all; staff see assigned branches; customers see their own accounts. Out-of-scope reads return 404. | `Banking.Platform.Identity/CurrentUser.cs`, `AccountAccessPolicy`, `AccountQueries` |
| Audit | Commands (succeeded/failed/denied) and denied queries written to `audit.AuditEntries` in a separate scope. | `AuditBehavior`, `DatabaseAuditTrail` |
| Validation | FluentValidation in `ValidationBehavior`; failures become RFC 9457 400 responses with field errors. | `ValidationBehavior`, `GlobalExceptionHandler` |
| Errors | ProblemDetails with `code`, `traceId`, `correlationId`; no stack traces or internals. | `GlobalExceptionHandler`, `ServiceCollectionExtensions` |
| Correlation | `X-Correlation-ID` accepted only if it matches `^[A-Za-z0-9\-_.]{8,64}$`, otherwise generated; echoed on responses, stored in outbox and audit rows. | `CorrelationIdMiddleware` |
| Logging | Serilog, structured, source-generated `LoggerMessage` methods. Account numbers render masked by default (`AccountIdentifier.ToString()`); list responses carry only the masked form. `SensitiveDataMasker` is available for new log sites but not yet used by production code. Tokens and passwords are never logged. | `Banking.Platform.Observability`, `AccountIdentifier` |
| Telemetry | OpenTelemetry traces (ASP.NET Core excluding `/health`, HttpClient, SqlClient) and metrics (ASP.NET Core, HttpClient, runtime, `Banking.Application` meter); OTLP exporter only when configured. | `ObservabilityRegistration` |
| Rate limiting | Fixed window per caller (`sub` or remote IP): 300 reads/min, 60 writes/min (configurable). Health endpoints exempt. | `ServiceCollectionExtensions.AddRateLimiting` |
| Health | `/health/live` (process only), `/health/ready` (every module DbContext can connect). | `WebApplicationExtensions` |
| API versioning | URL segment (`/api/v1/...`), one OpenAPI document per version, Scalar UI when `OpenApi:Enabled`. | `ServiceCollectionExtensions.AddHttpSurface` |

## 5. Quality attributes and trade-offs

| Attribute | Approach | Trade-off accepted |
|---|---|---|
| Modularity | Project-level boundaries + architecture tests | More projects (5 per module) than a layered monolith |
| Consistency | Each module commits its aggregate and outbox rows in one transaction | Cross-module consistency is eventual |
| Security | Fail closed: missing permission attribute, missing profile, missing IdP config and synthetic adapters outside dev all stop the request or the process | Development requires more setup (user-jwts, user-secrets) |
| Operability | One deployable, one database | Modules cannot be scaled or deployed independently ([ADR-0001](adr/0001-modular-monolith.md)) |
| Scalability | Stateless API | Outbox processor is single-instance until row claiming or a lease is added |

## 6. Assumptions

- A bank identity provider (OIDC) will issue access tokens with `sub` and `role` claims; the roles are the five in
  `PlatformRoles`. Role names the platform does not know are ignored.
- Branch assignments and the customer link of a user come from a bank-administered process that writes
  `identity.UserAccessProfiles`; no administration UI exists yet.
- Balances are owned by a core banking system; this platform stores only a balance *reference* for closure checks.
