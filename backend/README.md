# Banking Platform — Backend (.NET)

ASP.NET Core (.NET 10) modular monolith. Every module and every shared concern is a **class library**; one host
project composes them. Use cases follow **CQRS with MediatR 12.5**: each command or query is a request type with one
handler, and cross-cutting rules run as pipeline behaviours.

Run every command in this README from the `backend/` folder.

## Folder structure

```text
backend/
  BankingPlatform.sln
  Directory.Build.props          build settings for every project (nullable, analyzers, warnings as errors)
  Directory.Packages.props       central package versions
  global.json                    .NET SDK pin, Microsoft.Testing.Platform runner
  dotnet-tools.json              dotnet-ef
  src/
    BuildingBlocks/              shared kernel class libraries (reference no module)
      Banking.BuildingBlocks.Domain           Entity, AggregateRoot, IDomainEvent, DomainException, Guard
      Banking.BuildingBlocks.Application      ICommand / IQuery, pipeline behaviours, ICurrentUser, [RequiresPermission]
      Banking.BuildingBlocks.Contracts        IIntegrationEvent, IIntegrationEventHandler
      Banking.BuildingBlocks.Infrastructure   ModuleDbContext, outbox
    Platform/                    technical services class libraries (reference no module)
      Banking.Platform.Persistence | Messaging | Identity | Audit | Observability
    Modules/
      AccountManagement/         one business module = five class libraries
        Banking.Modules.AccountManagement.Domain           aggregates, value objects, domain events
        Banking.Modules.AccountManagement.Application      Features/<Area>/Commands|Queries/<UseCase>/
        Banking.Modules.AccountManagement.Contracts        what other modules may use: integration events, module API
        Banking.Modules.AccountManagement.Infrastructure   EF Core DbContext, migrations, repositories, adapters
        Banking.Modules.AccountManagement.Presentation     controllers and request models
      CustomerManagement/ FundTransfer/ TransactionManagement/               implemented
      LoanManagement/ PaymentManagement/                                     README placeholders
    Host/
      BankingPlatform.Api        the only executable: composition root, middleware, module catalog
  tests/                         Domain, Application, Platform, Architecture, Integration and API test projects
  database/                      generated idempotent migration scripts, least-privilege login template
```

## CQRS with MediatR

A use case lives in one folder inside the module's Application project:

```text
Features/Accounts/
  Commands/CreateAccount/      CreateAccountCommand.cs   CreateAccountHandler.cs   CreateAccountValidator.cs
  Queries/GetAccounts/         GetAccountsQuery.cs       GetAccountsHandler.cs     GetAccountsValidator.cs
  Queries/GetAccountById/      ...
  Queries/GetAccountBalance/   ...
```

- **Commands** implement `ICommand<TResult>` and change state through the write-side repositories.
- **Queries** implement `IQuery<TResult>` and read through `IAccountQueries` (read-only projections, no tracking).
- Every request carries `[RequiresPermission(...)]`. The architecture tests fail if one doesn't.
- Controllers in the Presentation project only map HTTP to a request and call `ISender.Send(...)`.

Every request passes through these behaviours, in order (`Banking.BuildingBlocks.Application/DependencyInjection.cs`):

```text
Logging → Performance → Audit → Authorization → Validation (FluentValidation) → Handler
```

Domain events raised by aggregates are written to the module's outbox in the same transaction, then published by the
outbox processor (ADR-0004). Module boundaries and layer directions are enforced by `tests/Architecture.Tests`.
Details: [docs/03-architecture/backend-architecture.md](../docs/03-architecture/backend-architecture.md) and
[modular-monolith-design.md](../docs/03-architecture/modular-monolith-design.md).

## Run

```bash
dotnet tool restore
dotnet build BankingPlatform.sln

# 1. Connection string: kept in user-secrets, never in appsettings
dotnet user-secrets set "ConnectionStrings:BankingPlatform" \
  "Server=(localdb)\MSSQLLocalDB;Database=BankingPlatform_Dev;Trusted_Connection=True;TrustServerCertificate=True" \
  --project src/Host/BankingPlatform.Api

# 2. Start the API (Development: applies migrations and seeds synthetic data on startup)
dotnet run --project src/Host/BankingPlatform.Api --launch-profile http
# http://localhost:5080   /health/live, /health/ready, /scalar (API reference), /openapi/v1.json
```

### Development tokens

Development uses real JWT validation with tokens issued locally by `dotnet user-jwts`. There is no authentication
bypass.

```bash
dotnet user-jwts create --project src/Host/BankingPlatform.Api --name dev-teller --role Teller
dotnet user-jwts create --project src/Host/BankingPlatform.Api --name dev-admin  --role BankAdmin
dotnet user-jwts create --project src/Host/BankingPlatform.Api --name dev-customer --role Customer
```

- The token's `role` claim decides permissions.
- Data scope does not come from the token. It comes from the bank-owned `identity.UserAccessProfiles` table, seeded
  in Development from `Identity:DevelopmentProfiles` for `dev-admin`, `dev-auditor`, `dev-manager`, `dev-teller`
  and `dev-customer`.
- A subject without an active profile can see nothing.

Outside Development and Testing, the API refuses to start unless `Authentication:Schemes:Bearer:Authority` points at
the bank's identity provider. See [docs/06-security/security-architecture.md](../docs/06-security/security-architecture.md).

## Test

```bash
dotnet test --solution BankingPlatform.sln

# Run integration tests against an existing server instead of Testcontainers:
BANKING_TEST_SQLSERVER="Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True" \
  dotnet test --solution BankingPlatform.sln
# BANKING_TEST_REQUIRE_DATABASE=true turns "skipped: no database" into a failure (used in CI).
```

## Add a module

Create the five class libraries under `src/Modules/<Name>/` following AccountManagement, add them to
`BankingPlatform.sln`, and register the module in the host's module catalog. Step by step:
[modular-monolith-design.md](../docs/03-architecture/modular-monolith-design.md).
