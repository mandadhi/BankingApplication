# ADR-0002: One SQL Server schema and one DbContext per module

- Status: Accepted
- Date: 2026-12-15

## Context

The modules share one SQL Server database, which is cheap to operate, gives one backup and point-in-time-restore story, and allows local transactions. Without rules, modules would join each other's tables and the boundaries of ADR-0001 would erode in the database.

## Decision

- Each module, and each platform component that stores data, owns exactly one schema and one `DbContext`:
  - `account`: `AccountManagementDbContext`;
  - `identity`: `IdentityAccessDbContext`;
  - `audit`: `AuditDbContext`.
- Module contexts derive from `ModuleDbContext`, which sets the default schema, applies `PlatformConventions` (`decimal(19,4)`, `datetimeoffset(7)`) and includes the module's `OutboxMessages` table.
- Each context keeps its own `__EFMigrationsHistory` table **inside its schema** (`MigrationsHistoryTable(..., schema)`), and its migrations live in its own Infrastructure project. Migrations are applied per context by `DatabaseMigrator` (`Database:ApplyMigrationsOnStartup`, which is on only in Development) or by idempotent scripts in `backend/database/scripts/`.
- There are no cross-schema foreign keys or queries. A module refers to another module's entities by identifier (e.g. `CustomerId` is a value object, not a navigation).
- Registration goes through `PersistenceRegistration.AddModuleDbContext<T>`, which also adds a readiness health check per context and fails fast if the connection string is missing.

## Alternatives considered

| Option | Why rejected |
|---|---|
| Single shared DbContext | Couples every module's model and migrations; any module can query any table. |
| Database per module | Strongest isolation, but more operational cost (backups, connections, credentials) than needed now. It is the extraction path if required. |
| Shared `dbo` schema with table prefixes | No security boundary: schema-level `GRANT`/`DENY` is impossible. |

## Consequences

Positive
- Ownership is explicit and can be secured with schema-level permissions (`backend/database/scripts/90-least-privilege-app-user.sql`: append-only `audit`, read-only `identity`).
- A module can be moved to its own database by changing only its connection.
- Migration histories cannot collide.

Negative
- No database-enforced referential integrity across modules. Consistency across modules is eventual (ADR-0004).
- A business operation that spans modules cannot use one local transaction. The same applies to audit records, which `DatabaseAuditTrail` writes in its own scope and which are therefore not atomic with business writes.
- `identity` is a reserved T-SQL word and must always be bracketed in hand-written SQL.

## Follow-ups and revisit triggers

- CI runs `dotnet ef migrations has-pending-model-changes` per context to catch model drift.
- Move a schema to its own database if its load, retention or compliance needs diverge.
