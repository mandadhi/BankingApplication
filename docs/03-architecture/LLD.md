# Low-level design

All names below are real types and files in the repository. Paths are relative to `backend/src/` unless stated.

## 1. Host composition (start-up)

`Program.cs` builds the host with `ValidateScopes` and `ValidateOnBuild` enabled, then:

1. `AddPlatformObservability` (Serilog, OpenTelemetry, correlation context).
2. `AddBankingPlatform` (`Host/BankingPlatform.Api/Extensions/ServiceCollectionExtensions.cs`):
   1. `AddPlatformMessaging`: `OutboxOptions` (validated on start), `IntegrationEventTypeRegistry`, `IEventBus` → `InMemoryEventBus`.
   2. `AddPlatformIdentity`: JwtBearer, fallback authorization policy, `IdentityAccessDbContext`, `PermissionEvaluator`, `CurrentUser`.
   3. `AddPlatformAudit`: `AuditDbContext`, `IAuditTrail` → `DatabaseAuditTrail`.
   4. `DatabaseMigrator`.
   5. For each `ModuleDescriptor` in `ModuleCatalog.All` whose `Modules:{Name}:Enabled` is not `false`: `IModule.Register(...)`.
   6. `AddApplicationPipeline(ApplicationAssemblies of enabled modules)`: MediatR handlers and the five behaviours.
   7. HTTP surface: controllers plus each module's presentation assembly as an application part, ProblemDetails,
      API versioning and OpenAPI, rate limiter, CORS policy `ui`, forwarded headers, HSTS.
3. `InitializeDatabaseAsync`: applies migrations for every registered `MigratableContext` when
   `Database:ApplyMigrationsOnStartup` is true; runs `IDevelopmentDataSeeder`s (ordered) only in Development and when
   `Database:SeedDevelopmentData` is true.
4. `UseBankingPlatform`: the middleware order, controllers, health endpoints, OpenAPI/Scalar if enabled.

## 2. MediatR pipeline

Registration order in `BuildingBlocks.Application/DependencyInjection.cs` defines execution order (outermost first):

| # | Behaviour | Responsibility | Notes |
|---|---|---|---|
| 1 | `LoggingBehavior` | Logs request name and outcome | Never logs the request body |
| 2 | `PerformanceBehavior` | Records duration on the `Banking.Application` meter; logs a warning above 500 ms | |
| 3 | `AuditBehavior` | Writes an `AuditRecord` for every command (Succeeded/Failed/Denied) and for denied queries | Placed *outside* authorization so denials are audited |
| 4 | `AuthorizationBehavior` | Requires `[RequiresPermission]` on the request type; checks `ICurrentUser.HasPermission` | Throws `ForbiddenAccessException` (403) |
| 5 | `ValidationBehavior` | Runs all `IValidator<TRequest>` | Runs only after authorization, so unauthorized callers learn nothing from validation messages |

Resource-level rules (branch, ownership) run in handlers, where the resource is known.

## 3. Sequence: list accounts with scope filtering

```mermaid
sequenceDiagram
    autonumber
    actor U as Teller (BR001)
    participant MW as Middleware<br/>(correlation, authN, rate limit)
    participant C as AccountsController
    participant M as MediatR pipeline
    participant H as GetAccountsHandler
    participant P as AccountAccessPolicy
    participant CU as CurrentUser
    participant IDB as IdentityAccessDbContext<br/>[identity].UserAccessProfiles
    participant Q as AccountQueries
    participant DB as AccountManagementDbContext<br/>[account].BankAccounts

    U->>MW: GET /api/v1/accounts?status=Active (Bearer JWT)
    MW->>MW: validate JWT (issuer, audience, lifetime, signature)
    MW->>C: authenticated principal (sub, role)
    C->>M: Send(GetAccountsQuery)
    M->>M: Logging → Performance → Audit
    M->>CU: HasPermission("accounts.read")
    CU-->>M: true (roles filtered to PlatformRoles.All)
    M->>M: Validation (paging limits, status)
    M->>H: Handle
    H->>P: GetScopeAsync
    P->>CU: GetAccessScopeAsync
    CU->>IDB: profile by SubjectId (active only)
    IDB-->>CU: branches [BR001]
    CU-->>H: UserAccessScope(IsGlobal=false, CustomerId=null, [BR001])
    alt no scope at all
        H-->>C: empty page
    else scoped
        H->>Q: ListAsync(AccountListCriteria with scope + filters)
        Q->>DB: SELECT ... WHERE Branch IN (BR001) AND Status = Active ORDER BY RequestedAtUtc DESC OFFSET/FETCH
        DB-->>Q: rows
        Q-->>H: PagedResult of AccountSummaryDto (masked numbers)
    end
    H-->>C: result
    C-->>U: 200 OK + X-Correlation-ID
```

Scope rules (`AccountQueries.ListAsync`): global scope adds no predicate; a customer scope restricts to
`CustomerId`; a staff scope restricts to the assigned branches; request filters (`status`, `branchCode`,
`customerId`) only narrow further and can never widen the scope. `GetAccountById` returns **404** (not 403) for an
out-of-scope account so that existence is not disclosed.

## 4. Sequence: create account, outbox and publication

```mermaid
sequenceDiagram
    autonumber
    actor U as Teller
    participant C as AccountsController
    participant L as Logging / Performance
    participant A as AuditBehavior
    participant Z as AuthorizationBehavior
    participant V as ValidationBehavior
    participant H as CreateAccountHandler
    participant E as ICustomerEligibilityService
    participant G as SqlAccountNumberGenerator
    participant UoW as AccountManagementUnitOfWork
    participant I as DomainEventsToOutboxInterceptor
    participant SQL as SQL Server [account]
    participant AT as DatabaseAuditTrail
    participant OP as OutboxProcessor (AccountManagementDbContext)
    participant BUS as InMemoryEventBus

    U->>C: POST /api/v1/accounts {customerId, accountTypeCode, currency, branchCode}
    C->>L: Send(CreateAccountCommand)
    L->>A: next
    A->>Z: next
    Z->>Z: [RequiresPermission("accounts.create")] + HasPermission
    Z->>V: next
    V->>V: CreateAccountValidator
    V->>H: Handle
    H->>H: scope.CanAccessBranch(branchCode) else 403
    H->>E: CheckAsync(customerId)
    E-->>H: Eligible (Synthetic in dev, Unavailable → 503 elsewhere)
    H->>G: NextAsync()
    G->>SQL: SELECT NEXT VALUE FOR [account].[AccountNumberSequence]
    G-->>H: 11 digits + Luhn check digit
    H->>H: BankAccount.Open(...) raises AccountOpenedDomainEvent, status PendingApproval
    H->>UoW: SaveChangesAsync
    UoW->>I: SavingChangesAsync
    I->>I: AccountIntegrationEventMapper.Map → AccountCreatedIntegrationEvent
    I->>SQL: INSERT BankAccounts, AccountStatusHistory, OutboxMessages (one transaction)
    H-->>A: CreateAccountResult (masked number)
    A->>AT: RecordAsync(Succeeded) in its own scope → [audit].AuditEntries
    A-->>C: result
    C-->>U: 201 Created, Location: /api/v1/accounts/{id}

    loop every Messaging:Outbox:PollingInterval
        OP->>SQL: unprocessed rows, AttemptCount < MaxAttempts, oldest first, BatchSize
        OP->>OP: IntegrationEventTypeRegistry.Resolve(type) (allow-list)
        OP->>BUS: PublishAsync(event)
        BUS->>BUS: new DI scope, every IIntegrationEventHandler of the event type (none registered yet)
        OP->>SQL: MarkProcessed / MarkFailed (error truncated to 2000 chars)
    end
```

Failure behaviour:

| Failure | Result |
|---|---|
| Missing permission | `ForbiddenAccessException` → 403, audited as Denied |
| Validation | 400 ProblemDetails with errors, audited as Failed (`ValidationException`) |
| Branch outside scope | 403, audited as Denied |
| Customer not eligible | `DomainException("account.customer_not_eligible")` → 422 |
| Eligibility service unavailable | `DependencyUnavailableException` → 503 |
| Concurrent update (rowversion) | `ConflictException` → 409 |
| Audit write fails | Logged at Critical; the committed business change is **not** rolled back (audit is not atomic with the business write) |
| Event handler fails | Outbox row stays unprocessed and is retried up to `MaxAttempts`; handlers must be idempotent |

## 5. Account aggregate

```mermaid
stateDiagram-v2
    [*] --> PendingApproval: Open (requester = authenticated user)
    PendingApproval --> Active: Activate (approver ≠ requester)
    PendingApproval --> Rejected: Reject
    Active --> Frozen: Freeze
    Frozen --> Active: Unfreeze
    Active --> Closed: Close (balance reference = 0)
    Frozen --> Closed: Close (balance reference = 0)
    Rejected --> [*]
    Closed --> [*]
```

Only `Open` is reachable through the API today. `Activate`, `Reject`, `Freeze`, `Unfreeze` and `Close` are implemented
and unit-tested on `BankAccount` (`Modules/AccountManagement/Banking.Modules.AccountManagement.Domain/Accounts/BankAccount.cs`)
but have **no commands, handlers or endpoints yet**. Every transition appends an `AccountStatusHistory` row and raises
a domain event that the mapper turns into an integration event.

## 6. Data access

| Side | Type | Technique |
|---|---|---|
| Write | `BankAccountRepository`, `AccountTypeRepository`, `AccountManagementUnitOfWork` | Tracked aggregates; optimistic concurrency via `RowVersion` shadow property; `DbUpdateConcurrencyException` → `ConflictException` |
| Read | `AccountQueries` | `AsNoTracking`, projection to DTOs by hand ([ADR-0008](adr/0008-no-automapper-hand-written-projections.md)), stable ordering for paging |
| Numbers | `SqlAccountNumberGenerator` | SQL sequence `account.AccountNumberSequence` + Luhn digit; unique index on `AccountNumber` |

Repositories and the unit of work are `internal`; the architecture tests (`Repositories_AreNotPublic`) enforce it.

## 7. Configuration keys

| Key | Default (appsettings.json) | Development |
|---|---|---|
| `ConnectionStrings:BankingPlatform` | not set (start-up fails with guidance) | user-secrets or environment variable |
| `Database:ApplyMigrationsOnStartup` / `SeedDevelopmentData` | false / false | true / true |
| `Authentication:Schemes:Bearer:Authority` | required outside Development/Testing | not used (user-jwts signing key) |
| `Authentication:RoleClaimType` | `role` | `role` |
| `Modules:AccountManagement:Enabled` | true | true |
| `Modules:AccountManagement:Integrations:CustomerVerification` / `BalanceProvider` | `Unavailable` | `Synthetic` |
| `Messaging:Outbox:{Enabled,PollingInterval,BatchSize,MaxAttempts}` | true, 5 s, 20, 5 | same |
| `RateLimiting:{ReadPermitsPerMinute,WritePermitsPerMinute}` | 300 / 60 | same |
| `Cors:AllowedOrigins` | empty | `http://localhost:4200` |
| `OpenApi:Enabled` | false | true |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | unset (no export) | unset |
