# Glossary

| Term | Meaning in this platform |
|---|---|
| **Access profile** | Bank-owned record in `identity.UserAccessProfiles` that links an authenticated subject (`sub` claim) to a data scope: global, one customer, or a set of branches. Scope is never taken from token claims or request data. |
| **Access scope** | `UserAccessScope(IsGlobal, CustomerId, BranchCodes)`: what data a user may see. Bank admins and auditors are global; staff see their assigned branches; customers see their own accounts. |
| **Account identifier / account number** | 12-digit customer-facing number. The last digit is a Luhn check digit. `ToString()` and list responses show the masked form, for example `********0107`. |
| **Account status** | `PendingApproval`, `Active`, `Frozen`, `Closed`, `Rejected`. `Closed` and `Rejected` are terminal. |
| **Aggregate** | A cluster of domain objects changed together through one root, for example `BankAccount` with its status history. |
| **ADR** | Architecture Decision Record, under `docs/03-architecture/adr`. |
| **Audit trail** | Append-only record of who did what, when, with what outcome (`audit.AuditEntries`). Separate from logs. |
| **Building blocks** | Shared, module-agnostic code under `backend/src/BuildingBlocks`: base domain types, CQRS abstractions, pipeline behaviours, outbox. Never references modules. |
| **Command / query** | CQRS requests. A command changes state (`ICommand<T>`); a query reads (`IQuery<T>`). Both go through the MediatR pipeline. |
| **Contracts project** | `Banking.Modules.<Module>.Contracts`: the only assembly another module may reference. It holds integration events and the module API interface. |
| **Correlation ID** | Per-request identifier from the `X-Correlation-ID` header (validated) or generated. Returned in responses and ProblemDetails, written to logs, audit and outbox rows. |
| **Development token** | JWT issued locally by `dotnet user-jwts` and signed with a key kept in the developer's user-secrets. Outside Development and Testing the API refuses to start unless `Authentication:Schemes:Bearer:Authority` points to a real identity provider. See [ADR-0005](../03-architecture/adr/0005-identity-and-access-scope.md). |
| **Domain event** | In-process fact raised by an aggregate (for example `AccountOpenedDomainEvent`). Converted to an integration event in the outbox in the same transaction. |
| **Fail closed** | On missing configuration, an unavailable dependency, or missing permission metadata, refuse the operation instead of allowing it. |
| **Integration event** | Public, versioned message another module may consume (for example `AccountCreatedIntegrationEvent`). Never carries the account number. |
| **Maker-checker (four-eyes)** | The user who approves an account (checker) must differ from the user who requested it (maker). |
| **Module** | A business capability with its own layers, schema, permissions and contracts, registered through `IModule` in the host's `ModuleCatalog`. |
| **Modular monolith** | One deployable process whose modules have enforced boundaries ([ADR-0001](../03-architecture/adr/0001-modular-monolith.md)). |
| **Outbox** | Table `<schema>.OutboxMessages` written in the same transaction as business data and published afterwards by `OutboxProcessor<T>` ([ADR-0004](../03-architecture/adr/0004-transactional-outbox-in-memory-bus.md)). |
| **Permission** | Fine-grained right such as `accounts.read`. Roles are mapped to permissions by each module's `IModulePermissionProvider`. Every request type declares one with `[RequiresPermission]`. |
| **ProblemDetails** | RFC 9457 error body. This platform adds `code`, `traceId` and `correlationId`. |
| **Role** | One of `BankAdmin`, `BranchManager`, `Teller`, `Auditor`, `Customer` (`PlatformRoles`). Unknown role claims are ignored. |
| **Synthetic adapter** | Development-only stand-in for an external system (customer eligibility, balances). Refused at startup outside Development/Testing ([ADR-0009](../03-architecture/adr/0009-synthetic-adapters-fail-closed.md)). |
| **Unavailable adapter** | Default adapter outside Development: always throws `DependencyUnavailableException` (HTTP 503). |
