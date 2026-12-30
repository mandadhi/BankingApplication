# Modular monolith design

See [ADR-0001](adr/0001-modular-monolith.md) for why the platform is a modular monolith rather than microservices.

## Principles

1. **A module owns a business capability end to end**: domain model, use cases, HTTP endpoints, schema and migrations.
2. **Modules share nothing but contracts.** Another module's Domain, Application or Infrastructure code is off-limits;
   only its `*.Contracts` project may be referenced.
3. **Modules share no tables.** Each module has its own `DbContext`, schema and migration history
   ([ADR-0002](adr/0002-schema-per-module-dbcontexts.md)). Joins across schemas are not allowed.
4. **Explicit composition.** The host lists modules in `ModuleCatalog`; nothing is discovered by assembly scanning.
5. **Rules are executable.** Boundaries are enforced by `backend/tests/Architecture.Tests`, which fail the build in CI.

## Solution structure

```text
backend/src/
  BuildingBlocks/                  framework-free shared kernel (no module or platform references)
    Banking.BuildingBlocks.Domain           Entity, AggregateRoot, DomainEvent, DomainException, Guard
    Banking.BuildingBlocks.Contracts        IIntegrationEvent, IntegrationEvent, IIntegrationEventHandler
    Banking.BuildingBlocks.Application      CQRS markers, behaviours, ICurrentUser, RequiresPermission, IModule, auditing
    Banking.BuildingBlocks.Infrastructure   ModuleDbContext, OutboxMessage, DomainEventsToOutboxInterceptor
  Platform/                        technical services shared by all modules
    Banking.Platform.Persistence     AddModuleDbContext, DatabaseMigrator, design-time factory base
    Banking.Platform.Messaging       IEventBus, InMemoryEventBus, OutboxProcessor<T>, IntegrationEventTypeRegistry
    Banking.Platform.Identity        JwtBearer, CurrentUser, PermissionEvaluator, schema [identity]
    Banking.Platform.Audit           DatabaseAuditTrail, schema [audit]
    Banking.Platform.Observability   Serilog, OpenTelemetry, correlation id
  Modules/
    AccountManagement/               implemented: Domain, Application, Contracts, Infrastructure, Presentation
    CustomerManagement/ FundTransfer/ TransactionManagement/    implemented
    PaymentManagement/ LoanManagement/    README placeholders only
  Host/
    BankingPlatform.Api              composition root, middleware, ModuleCatalog, MeController
```

## Project references (actual)

```mermaid
flowchart BT
    subgraph BB["BuildingBlocks"]
        BBD["Domain"]
        BBC["Contracts"]
        BBA["Application"]
        BBI["Infrastructure"]
    end
    subgraph PL["Platform"]
        PP["Persistence"]
        PM["Messaging"]
        PI["Identity"]
        PA["Audit"]
        PO["Observability"]
    end
    subgraph AM["Modules/AccountManagement"]
        AMD["Domain"]
        AMC["Contracts"]
        AMA["Application"]
        AMI["Infrastructure"]
        AMP["Presentation"]
    end
    HOST["Host: BankingPlatform.Api"]

    BBA --> BBD
    BBA --> BBC
    BBI --> BBA
    PP --> BBI
    PM --> BBI
    PI --> PP
    PA --> PP
    PO --> BBA
    AMD --> BBD
    AMC --> BBC
    AMA --> AMD
    AMA --> AMC
    AMA --> BBA
    AMI --> AMA
    AMI --> PP
    AMI --> PM
    AMP --> AMA
    HOST --> PO
    HOST --> PI
    HOST --> PA
    HOST --> PM
    HOST --> PP
    HOST --> AMI
    HOST --> AMP
```

Arrows point from the referencing project to the referenced one.

## Module anatomy

| Project | Contains | May reference |
|---|---|---|
| `*.Domain` | Aggregates, value objects, domain events, error codes | `BuildingBlocks.Domain` only |
| `*.Contracts` | Integration events, synchronous module API interfaces and their DTOs | `BuildingBlocks.Contracts` only |
| `*.Application` | Commands, queries, handlers, validators, ports (repository and external-service interfaces), permissions, DTOs, event mapper | own Domain + Contracts, `BuildingBlocks.Application`, other modules' Contracts |
| `*.Infrastructure` | `DbContext`, EF configurations, migrations, repositories, adapters, seeders, the `IModule` implementation | own Application, `Platform.Persistence`, `Platform.Messaging` |
| `*.Presentation` | Controllers and HTTP request models; no business logic | own Application |

Conventions inside Application: one folder per use case (`Features/Accounts/Commands/CreateAccount/` holds the
command, its validator and its handler). Handlers are `internal sealed`.

## Enforced rules

| Rule | Test |
|---|---|
| No project reference cycles | `ProjectDependencyTests.ProjectGraph_HasNoCycles` |
| A module references another module only through `*.Contracts` | `Modules_ReferenceOtherModules_OnlyThroughContracts` |
| BuildingBlocks and Platform never reference modules | `SharedCode_NeverReferencesModules` |
| BuildingBlocks never reference Platform | `BuildingBlocks_NeverReferencePlatform` |
| Layers point inward (Domain → nothing; Application ↛ Infrastructure/Presentation; Presentation ↛ Infrastructure; Contracts ↛ module internals) | `ModuleLayers_PointInward` |
| Module Domain, Application and Contracts do not reference Platform or `BuildingBlocks.Infrastructure` | `ModuleDomainAndContracts_DoNotReferencePlatform` |
| Domain has no EF Core, ASP.NET Core, MediatR, FluentValidation or Platform dependency | `AssemblyDependencyTests.Domain_HasNoInfrastructureOrDispatcherDependencies` |
| Application has no infrastructure dependency | `Application_HasNoInfrastructureDependencies` |
| Contracts depend only on `BuildingBlocks.Contracts` | `Contracts_DependOnlyOnBuildingBlocksContracts` |
| Every request declares `[RequiresPermission]` | `EveryModuleRequest_DeclaresItsPermission` |
| Handlers are internal and sealed | `Handlers_AreInternalAndSealed` |
| Repositories are not public | `Repositories_AreNotPublic` |

The project-graph tests read the `.csproj` files under `backend/src/`, so they apply to modules added later without changes.

## Module registration mechanism

```mermaid
flowchart LR
    MC["ModuleCatalog.All<br/>(Host/Configuration/ModuleCatalog.cs)"] --> D["ModuleDescriptor(IModule, PresentationAssembly)"]
    D --> CFG{"Modules:{Name}:Enabled<br/>(default true)"}
    CFG -- yes --> R["IModule.Register(services, configuration, environment)"]
    R --> DB["AddModuleDbContext&lt;T&gt;(schema)<br/>+ readiness health check + MigratableContext"]
    R --> OB["AddModuleOutbox&lt;T&gt;(contracts assembly)"]
    R --> AP["Application services, permission provider,<br/>repositories, adapters, dev seeders"]
    CFG -- yes --> MED["AddApplicationPipeline(ApplicationAssemblies)"]
    CFG -- yes --> MVC["AddApplicationPart(PresentationAssembly)"]
```

A disabled module registers nothing: no handlers, no controllers, no outbox processor, no health check.

## Adding a module

Worked example: Customer Management (now implemented; see [Customer Management](customer-management.md)).

1. **Create the five projects** under `backend/src/Modules/CustomerManagement/`:
   `Banking.Modules.CustomerManagement.{Domain,Contracts,Application,Infrastructure,Presentation}`, with the references
   in the anatomy table. Add them to `BankingPlatform.sln`. Package versions come from `Directory.Packages.props`
   (do not put versions in project files).
2. **Domain**: aggregates derive from `AggregateRoot<TId>` and raise domain events. No framework references.
3. **Contracts**: public integration events (derive from `IntegrationEvent`) and, if other modules need synchronous
   answers, a narrow `ICustomerModuleApi` returning snapshot records. Never expose aggregates.
4. **Application**:
   - Declare permissions as constants (`customers.read`, ...) and implement `IModulePermissionProvider` to grant them
     to `PlatformRoles`.
   - Every command/query is a `record` implementing `ICommand<T>`/`IQuery<T>` with `[RequiresPermission(...)]`.
   - Apply data scope in handlers/queries through `ICurrentUser.GetAccessScopeAsync`; return 404 for out-of-scope reads.
   - Implement `IIntegrationEventMapper` for the domain events that should leave the module.
   - Add an `AddCustomerManagementApplication()` extension that registers validators, the permission provider,
     the mapper and the module API.
5. **Infrastructure**:
   - `CustomerManagementDbContext : ModuleDbContext` with `Schema = "customer"` (the base class applies
     `PlatformConventions` and maps the module's `OutboxMessages` table); an `IDesignTimeDbContextFactory` deriving from `DesignTimeDbContextFactoryBase<T>`.
   - `CustomerManagementModule : IModule` that calls `AddModuleDbContext<T>` (with `DomainEventsToOutboxInterceptor`),
     `AddModuleOutbox<T>(contractsAssembly)`, repositories and adapters. Synthetic adapters must be refused outside
     Development/Testing ([ADR-0009](adr/0009-synthetic-adapters-fail-closed.md)).
   - Create the first migration:
     `dotnet ef migrations add InitialCreate -p <Infrastructure> -s <Infrastructure> -c CustomerManagementDbContext -o Persistence/Migrations`.
6. **Presentation**: versioned controllers (`[ApiVersion(1.0)]`, `[Authorize]`, route `api/v{version:apiVersion}/customers`)
   that only translate HTTP ↔ MediatR; a public marker exposing the assembly.
7. **Host**: add project references to the module's Infrastructure and Presentation, and one entry in
   `ModuleCatalog.All`. Add `Modules:CustomerManagement` settings to `appsettings*.json`.
8. **Consumers**: if Account Management should use the new module (for example to replace
   `SyntheticCustomerEligibilityService`), it references `Banking.Modules.CustomerManagement.Contracts` only and
   implements its `ICustomerEligibilityService` port with an adapter in its Infrastructure.
9. **Tests**: domain, application and integration test projects under `backend/tests/CustomerManagement/`; the architecture
   tests cover the new projects automatically.
10. **Frontend**: a feature folder under `backend/src/app/features/customer-management/` (see
    [frontend-architecture.md](frontend-architecture.md#adding-a-feature)).
11. **Docs**: update the ERD, data dictionary, authorization matrix and OpenAPI document, and add an ADR if the module
    introduces a new architectural decision.

## Planned modules

| Module | Status | Planned schema | Depends on (contracts) |
|---|---|---|---|
| Account Management | Implemented (create/list/get/balance) | `account` | Customer Management, Transaction Management |
| Customer Management | Implemented | `customer` | Account Management, Transaction Management (read-only) |
| Transaction Management | Implemented | `transactions` | Account Management |
| Fund Transfer | Implemented | `transfer` | Account Management, Customer Management, Transaction Management |
| Payment Management | Placeholder README | `payment` | Fund Transfer, Account Management |
| Loan Management | Placeholder README | `loan` | Customer Management, Account Management |
| Card Management | Documentation only (no folder) | `card` | Account Management, Customer Management |
| Notification | Documentation only (no folder) | `notification` | Integration events of all modules |

## Trade-offs

- **Five projects per module** cost build time and ceremony; in return, the compiler and the architecture tests catch
  boundary violations that conventions alone would not.
- **One database** keeps operations simple and allows a single backup/restore; schema ownership plus "no cross-schema
  joins" keeps the option to split a module into its own database later.
- **Shared process** means one module's resource exhaustion affects others; rate limiting and per-module
  `Enabled` switches mitigate but do not isolate.
