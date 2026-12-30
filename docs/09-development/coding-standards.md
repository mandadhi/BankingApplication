# Coding standards

These standards describe how the code in this repository is already written. The build enforces most of them;
reviewers enforce the rest.

## 1. Build-enforced rules (.NET)

`Directory.Build.props` applies to every project:

| Setting | Value | Effect |
|---|---|---|
| `TargetFramework` | `net10.0` | One framework for all projects |
| `Nullable` | `enable` | Nullable reference types everywhere |
| `TreatWarningsAsErrors` | `true` | Any compiler or analyzer warning fails the build |
| `AnalysisLevel` / `AnalysisMode` | `latest` / `Default` | .NET analyzers on |
| `EnforceCodeStyleInBuild` | `true` | `.editorconfig` IDE rules at warning severity fail the build |
| `GenerateDocumentationFile` | `true` (CS1591 suppressed) | Needed for IDE0005; XML docs are encouraged on public contracts, not required everywhere |
| `NuGetAudit` | `all`, level `low` | Restore fails on any known-vulnerable direct or transitive package |

Test projects (anything under `/tests/`) additionally get `OutputType=Exe` (Microsoft.Testing.Platform), a global
`using Xunit;`, and suppressions for CA1707 (underscores in test names), CA1515 and CA2007.

### .editorconfig highlights

- File-scoped namespaces, `using` directives outside the namespace, `System` usings first (warning).
- Braces always (`csharp_prefer_braces = true:warning`).
- Private fields `_camelCase`; constants `PascalCase`; interfaces prefixed `I` (warning).
- Readonly fields where possible; no `this.` qualification.
- Unnecessary usings are errors (IDE0005).
- `var` preferred; primary constructors preferred.
- Intentionally disabled analyzers are listed with a reason in `.editorconfig` (for example CA2007 because ASP.NET
  Core has no synchronization context; CA1062 because nullable reference types cover it). Do not disable a rule
  without adding the reason next to it.
- Files under `**/Migrations/` are treated as generated code.
- LF line endings, UTF-8, 4 spaces in C#, 2 spaces in JSON/YAML/TS/HTML/SCSS/Markdown.

## 2. Packages

- **Central package management**: versions live only in `Directory.Packages.props`. A `PackageReference` in a
  `.csproj` never carries a `Version`. Transitive pinning is enabled; security pins are commented with the advisory ID.
- Before adding a package, check its licence and maintenance status and record the decision as described in
  [ADR-0006](../03-architecture/adr/0006-third-party-dependencies-and-licensing.md).
- Commercially licensed versions are not allowed without approval. In particular: MediatR stays on 12.x
  ([ADR-0003](../03-architecture/adr/0003-mediatr-12-licensing.md)); no AutoMapper
  ([ADR-0008](../03-architecture/adr/0008-no-automapper-hand-written-projections.md)); no FluentAssertions 8+ or Moq
  ([ADR-0007](../03-architecture/adr/0007-testing-stack.md)).

## 3. Project and layer rules

Each module has five projects: `Domain`, `Application`, `Contracts`, `Infrastructure`, `Presentation`. The
architecture tests (`backend/tests/Architecture.Tests`) fail the build pipeline when these are broken:

- Dependencies point inward: Presentation → Application → Domain; Infrastructure → Application → Domain.
- Domain references only `BuildingBlocks.Domain`. No EF Core, ASP.NET Core or MediatR in Domain.
- Application references no Infrastructure (no EF Core, no SqlClient).
- A module references another module **only** through that module's `Contracts` project.
- `Contracts` references only `BuildingBlocks.Contracts`.
- BuildingBlocks never reference Platform or Modules; Platform never references Modules.
- No project reference cycles.

How to add a module: [modular-monolith-design.md](../03-architecture/modular-monolith-design.md#adding-a-module).

## 4. CQRS conventions

Folder layout inside `Application`:

```
Features/<Area>/Commands/<Name>/<Name>Command.cs     public sealed record, ICommand<TResult> or ICommand
Features/<Area>/Commands/<Name>/<Name>Validator.cs   internal sealed, AbstractValidator<TCommand>
Features/<Area>/Commands/<Name>/<Name>Handler.cs     internal sealed, IRequestHandler<,>
Features/<Area>/Queries/<Name>/<Name>Query.cs        public sealed record, IQuery<TResult>
Features/<Area>/Queries/<Name>/<Name>Handler.cs      internal sealed
```

Example: `Features/Accounts/Commands/CreateAccount/CreateAccountCommand.cs`.

Rules (enforced by architecture tests where marked ✓):

- ✓ Every request type carries `[RequiresPermission("<module>.<permission>")]`. A request without it is rejected by
  `AuthorizationBehavior` at runtime (fail closed) and fails the architecture tests.
- ✓ Handlers are `internal sealed`.
- ✓ Repository implementations are not public.
- Commands return identifiers or small result records, never entities. Queries return DTOs.
- Never take the acting user, role or customer scope from the request. Use `ICurrentUser` (subject, roles, scope from
  `identity.UserAccessProfiles`).
- Resource-level checks (is this account in my scope?) happen in the handler or an access policy such as
  `AccountAccessPolicy`. Out-of-scope reads throw `NotFoundException` (404), not 403.
- Business rule violations throw `DomainException(code, message)` with a stable code from the module's error class
  (for example `AccountErrors`). The API maps them to 422.
- Input validation belongs in FluentValidation validators; invariants belong in the domain. Do not duplicate one in
  the other unless both are needed.
- Pipeline order (do not change without an ADR): Logging → Performance → Audit → Authorization → Validation → Handler.
- Use `TimeProvider` for time; pass UTC `DateTimeOffset` into the domain.

## 5. Domain model

- Aggregates derive from `AggregateRoot<TId>`; strongly typed IDs (`AccountId`) and value objects (`Currency`,
  `Money`, `BranchReference`, `AccountIdentifier`) validate on creation.
- State changes go through methods on the aggregate (`Activate`, `Freeze`, …), never public setters.
- Raise domain events with `Raise(...)`; the outbox interceptor converts them to integration events in the same
  transaction via the module's `IIntegrationEventMapper`.
- Persisted enum values are never renumbered.

## 6. Mapping

Hand-written projections only (`Select(...)` into DTO records, or explicit constructors). No AutoMapper or runtime
mapping libraries. Rationale: [ADR-0008](../03-architecture/adr/0008-no-automapper-hand-written-projections.md).

## 7. Persistence

- One `ModuleDbContext` per module, own schema, own migrations history table in that schema
  ([ADR-0002](../03-architecture/adr/0002-schema-per-module-dbcontexts.md)).
- Configuration through `IEntityTypeConfiguration<T>` classes; database check constraints for invariants that must
  hold even for direct SQL.
- Money: `decimal(19,4)`. Timestamps: `datetimeoffset(7)`, UTC.
- Raw SQL only through parameterised EF APIs (`SqlQuery`, `SqlQueryRaw` with parameters). Bracket the `[identity]`
  schema name, a reserved word in T-SQL.
- After a model change, add a migration and regenerate `backend/database/scripts` (see `backend/database/README.md`). CI fails if
  the model and migrations disagree.

## 8. Logging and sensitive data

Never log:

- passwords, access tokens, refresh tokens, signing keys, connection strings;
- full account numbers (use `AccountIdentifier.Masked`, which `ToString()` already returns);
- personal data that is not needed to diagnose the problem (names, addresses, national IDs, contact details).

Do:

- use structured logging with message templates (`logger.LogInformation("Account {AccountId} opened", id)`), never
  string interpolation;
- prefer `[LoggerMessage]` source-generated methods on hot paths (CA1848 is a suggestion);
- rely on the correlation ID enrichment instead of logging request details;
- mask identifiers before logging: in module code use the value object's masked form (`AccountIdentifier.Masked`); in platform and host code `SensitiveDataMasker.MaskTrailing` is available (modules do not reference `Platform.Observability`).

The audit trail is not a log: write to it only through `IAuditTrail` (done by `AuditBehavior` for commands and denied
requests).

## 9. Errors and API

- Throw the building-block exceptions (`NotFoundException`, `ForbiddenAccessException`, `ConflictException`,
  `DependencyUnavailableException`, `DomainException`, FluentValidation `ValidationException`). The global exception
  handler maps them to ProblemDetails; controllers contain no try/catch.
- Controllers are thin: map HTTP to a MediatR request and back. No business logic, no authorization logic beyond
  `[Authorize]`.
- Request records carry no data-annotation attributes; validation is FluentValidation's job.
- Conventions: [api-conventions.md](../05-api/api-conventions.md).

## 10. Tests (.NET)

- xUnit v3 on Microsoft.Testing.Platform, Shouldly for assertions, NSubstitute for test doubles, Testcontainers or
  `BANKING_TEST_SQLSERVER` for SQL Server, NetArchTest for architecture rules
  ([ADR-0007](../03-architecture/adr/0007-testing-stack.md)).
- Test names: `Method_State_ExpectedResult`.
- Pass `TestContext.Current.CancellationToken` to async calls (xUnit1051).
- Integration tests use real migrations against SQL Server, never the EF in-memory provider.
- Strategy: [testing-strategy.md](../07-testing/testing-strategy.md).

## 11. React (frontend)

- React 19 **function components and hooks only**; one component per file, named exports, file named after the
  component (`AccountTable.tsx` + `AccountTable.module.css` + `AccountTable.test.tsx`).
- **Server state** with TanStack Query (one hook per use case in the module's `hooks/`, query keys in `api/`).
  **Client state** with `useState`/`useReducer`; app-wide client state (auth, notifications) in small external
  stores read through `useSyncExternalStore`. No global state library.
- Modular structure: `app/` (composition root), `core/` (auth, HTTP, configuration, navigation, notifications,
  errors), `shared/` (business-agnostic components and helpers), `modules/<name>/` (api, hooks, components, pages,
  types, `routes.ts`, `index.ts` exporting a `FeatureModule`). Modules are lazy-loaded and registered in
  `app/modules.ts`. See [frontend-architecture.md](../03-architecture/frontend-architecture.md).
- Module boundaries are lint rules (`npm run lint`): import a module only through `@/modules/<name>`; `shared/`
  imports nothing from `core/`, `modules/` or `app/`.
- Strict TypeScript (`strict`, `noUnusedLocals`, `noImplicitReturns`, `verbatimModuleSyntax`). `npm run build`
  type-checks before bundling.
- Formatting with Prettier (`.prettierrc`: print width 100, single quotes). CI runs `npm run format:check`.
- The UI never makes authorization decisions that the server does not also make. Guards and hidden menu items are
  usability features only; the API is the enforcement point.
- Never put tokens in `localStorage`, URLs or logs. The development token lives in `sessionStorage` (development
  mode only).
- Unit and component tests with Vitest and Testing Library (`npm run test:ci`). Query the DOM by role and text, the
  way a user would; mock `fetch` (`mockFetch`) or a module's `api/` object, never component internals.

## 12. Comments and documentation

- Comment *why*, not *what*. Document security-relevant decisions at the point of enforcement.
- Update the relevant document under `docs/` in the same change as the code it describes. Significant decisions get
  an ADR ([ADR index](../03-architecture/adr/README.md)).
