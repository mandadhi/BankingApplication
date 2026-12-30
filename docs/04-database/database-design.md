# Database design

**Audience:** engineers and DBAs. **Status:** describes what is implemented (migration `InitialCreate` for each
context, EF Core 10.0.16, SQL Server 2022 / LocalDB). Planned items are marked as such.

See also: [ERD](ERD.md) · [Data dictionary](data-dictionary.md) · [backend/database/README.md](../../backend/database/README.md)

## 1. Principles

| Principle | How it is implemented |
|---|---|
| One database, one **schema per module** | `identity`, `audit`, `account`. Every module gets its own schema (e.g. `customer`, `transfer`). |
| One owner per schema | Each schema is written only by its own `DbContext` (`IdentityAccessDbContext`, `AuditDbContext`, `AccountManagementDbContext`). No context maps a table of another schema. |
| Independent migrations | Each context has its own migrations assembly folder and its own `__EFMigrationsHistory` table **inside its schema** (`[account].[__EFMigrationsHistory]`, …). Modules can be migrated, scripted and rolled back independently. |
| No cross-schema foreign keys | By design. References across modules are plain identifiers (e.g. `BankAccounts.CustomerId`, `AuditEntries.ResourceId`). Consistency across modules is eventual, via integration events and the outbox. This keeps a module extractable to its own database later. |
| Database enforces invariants, too | Check constraints mirror domain rules (status ranges, closed/activated timestamps, currency length). The domain is still the primary guard; constraints catch bugs and out-of-band writes. |
| Optimistic concurrency | `rowversion` column on aggregates that are updated (`BankAccounts`, `UserAccessProfiles`). A stale update surfaces as HTTP 409. |
| Platform conventions | `PlatformConventions`: all `decimal` → `decimal(19,4)`; all `DateTimeOffset` → `datetimeoffset(7)`; timestamps are UTC and suffixed `Utc`. |
| Keys | `uniqueidentifier` keys generated in the application. Account aggregates and history use **GUID v7** (time-ordered, less index fragmentation than random GUIDs); `UserAccessProfiles` currently uses random GUIDs (`Guid.NewGuid`), which is fine at its volume. `AuditEntries` uses a `bigint IDENTITY` (append-only, ordered). |

## 2. Schemas

| Schema | Owner | Tables | Purpose |
|---|---|---|---|
| `identity` | Platform.Identity | `UserAccessProfiles`, `UserBranchAssignments` | Bank-owned **data scope** for authenticated subjects (which customer a user is, which branches staff serve). Roles are *not* stored here; they come from the identity provider token. |
| `audit` | Platform.Audit | `AuditEntries` | Append-only audit trail of commands (succeeded/failed/denied) and denied queries. |
| `account` | AccountManagement | `AccountTypes`, `BankAccounts`, `AccountStatusHistory`, `OutboxMessages`; sequence `AccountNumberSequence` | Account aggregate, its lifecycle history, reference data, and the module's transactional outbox. |
| `customer` | CustomerManagement | `Customers`, `CustomerAddresses`, `CustomerDocuments`, `CustomerDocumentContents`, `CustomerApplications`, `CustomerApplicationHistory`, `CustomerKycRecords`, `CustomerRelationships`, `CustomerNotifications`, `CustomerAuditLogs`, `OutboxMessages`; sequence `CustomerNumberSequence` | Customers, onboarding, documents and joint holders: see the [data dictionary](data-dictionary.md). |

> `identity` is a **reserved keyword** in T-SQL. EF always brackets it; any hand-written SQL must write
> `[identity].[UserAccessProfiles]`. The name was kept for clarity; the trade-off is documented here and in
> `backend/database/README.md`.

## 3. Account Management (`account`)

### Account number generation

- `CREATE SEQUENCE [account].[AccountNumberSequence] START WITH 10000000001 INCREMENT BY 1 MAXVALUE 99999999999 NO CYCLE`
- The application (`SqlAccountNumberGenerator`) takes `NEXT VALUE FOR` (11 digits) and appends a **Luhn check digit**
  → 12-digit `char(12)` account number, unique by `IX_BankAccounts_AccountNumber`.
- Sequences are non-transactional: numbers consumed by rolled-back transactions are skipped (gaps are expected and
  acceptable; numbers are never reused). `NO CYCLE` makes exhaustion an error instead of silent reuse.
- `NEXT VALUE FOR` cannot be used in a subquery, so the generator runs a standalone `SELECT NEXT VALUE FOR …`.

### Lifecycle constraints

`Status` is a `tinyint` mapped from the `AccountStatus` enum (values are persisted; never renumber):

| Value | Status | Terminal |
|---|---|---|
| 1 | PendingApproval | no |
| 2 | Active | no |
| 3 | Frozen | no |
| 4 | Closed | yes |
| 5 | Rejected | yes |

| Constraint | Rule |
|---|---|
| `CK_BankAccounts_Status` | `Status BETWEEN 1 AND 5` |
| `CK_BankAccounts_ActivatedAt` | `Status IN (1, 5) OR ActivatedAtUtc IS NOT NULL`: Active, Frozen and Closed accounts must have been activated |
| `CK_BankAccounts_ClosedAt` | `ClosedAtUtc` is set **iff** `Status = 4` |
| `CK_BankAccounts_Currency` | `LEN(Currency) = 3` (ISO 4217 format; the supported set is validated in the application) |
| `CK_AccountStatusHistory_FromStatus` / `_ToStatus` | Status values in range |
| `CK_AccountTypes_Category` | `Category BETWEEN 1 AND 3` |

Allowed transitions (`AccountStatusRules`, enforced in the domain): PendingApproval → Active | Rejected;
Active ⇄ Frozen; Active | Frozen → Closed. Activation requires a different user from the requester (maker-checker).
**Implemented in the domain only:** there are no use cases or endpoints yet for activate/reject/freeze/unfreeze/close.

### Status history

Every transition appends an `AccountStatusHistory` row (`FromStatus` is `NULL` for the creation row) in the same
transaction as the account change. Rows are never updated. FK to `BankAccounts` uses `ON DELETE NO ACTION`:
accounts are closed, never deleted.

### Transactional outbox

`OutboxMessages` is written by `DomainEventsToOutboxInterceptor` during `SaveChanges`, in the **same transaction** as
the aggregate change. Each message holds an integration event (type name from the `IntegrationEventTypeRegistry`
allow-list + JSON content), the correlation id, and processing state. `OutboxProcessor<AccountManagementDbContext>`
polls `IX_OutboxMessages_Unprocessed` (filtered index `WHERE ProcessedOnUtc IS NULL`) and publishes through
`IEventBus`. Integration events never contain the account number.

Limitations: the processor assumes a **single API instance** (no row locking / leasing yet); processed rows are not
yet purged (retention job planned).

### Reference data

`AccountTypes` is seeded by the migration (`HasData`) and ships to every environment:

| Code | Name | Category |
|---|---|---|
| `SAVINGS` | Savings Account | 1 |
| `CURRENT` | Current Account | 2 |
| `SALARY` | Salary Account | 3 |

## 4. Identity access (`identity`)

- `UserAccessProfiles.SubjectId` (unique) is the `sub` claim of the identity provider token.
- `CustomerId` links a Customer-role subject to the customer it represents (filtered index where not null).
- `UserBranchAssignments` (PK `ProfileId, BranchCode`, cascade delete with the profile) lists branches a
  BranchManager/Teller serves.
- `IsActive = 0` or a missing profile ⇒ the user has **no data scope** (deny by default), even with a valid token.
- Profiles are maintained by the bank's identity administration process (**planned**; there is no admin API yet).
  In Development, `DevelopmentIdentitySeeder` creates profiles for `dev-*` subjects from configuration.

## 5. Audit (`audit`)

- `AuditEntries` is append-only: the least-privilege template grants the application `INSERT` and **denies**
  `UPDATE`/`DELETE` on the schema.
- `Outcome`: 1 Succeeded, 2 Failed, 3 Denied (`CK_AuditEntries_Outcome`).
- Indexed for the three expected investigations: by actor and time, by module and resource, and by time.
- No personal data or account numbers are written; `ResourceId` is an internal id (e.g. the account GUID).
- Written by `DatabaseAuditTrail` through its own `DbContext` scope, so it is **not atomic** with the business
  transaction (see [threat model](../06-security/threat-model.md)).

## 6. Migrations workflow

| Task | Command / artefact |
|---|---|
| Add a migration | `dotnet ef migrations add <Name> -p <project> -s <project> -c <Context> -o <MigrationsFolder>` (see `backend/database/README.md`) |
| Development | API applies pending migrations at startup when `Database:ApplyMigrationsOnStartup=true` (on in `appsettings.Development.json`, off in base `appsettings.json`) |
| Higher environments | Run the generated **idempotent** scripts `backend/database/scripts/00-identity-migrations.sql`, `00-audit-migrations.sql`, `01-account-migrations.sql` with a short-lived deployment principal; keep `ApplyMigrationsOnStartup=false` |
| Drift check | CI runs `dotnet ef migrations has-pending-model-changes` for each context |
| Design time | `DesignTimeDbContextFactoryBase<T>` reads `ConnectionStrings__BankingPlatform`, falling back to LocalDB `BankingPlatform_Design` |

Order: `identity` and `audit` (00-*) before `account` (01-*). There are no dependencies between them today; the
ordering is a convention for future platform-first changes.

## 7. Security of the database

- **No connection string is committed.** Development uses user-secrets or the `ConnectionStrings__BankingPlatform`
  environment variable; the API fails fast with a clear message when it is missing.
- **Least privilege** (`backend/database/scripts/90-least-privilege-app-user.sql`, template run with sqlcmd variables):

  | Schema | Runtime grants |
  |---|---|
  | `account` | `SELECT, INSERT, UPDATE` (no `DELETE`); `UPDATE` on `AccountNumberSequence` for `NEXT VALUE FOR` |
  | `identity` | `SELECT` only |
  | `audit` | `INSERT` only; `DENY UPDATE, DELETE` |

  The runtime principal has no DDL rights; migrations run under a separate deployment principal. Prefer Microsoft
  Entra / managed identity over SQL logins.
- Connection resiliency: SQL Server retry-on-failure (`Database:MaxRetryCount`, default 5) and command timeout
  (`Database:CommandTimeoutSeconds`, default 30).
- **Planned / not yet in place:** TDE and backup encryption (environment responsibility), Always Encrypted or column
  encryption for account numbers, row-level security, audit table archival and tamper-evidence (hash chaining),
  outbox retention.

## 8. Development data

All seeded data is synthetic. See [backend/database/seed/README.md](../../backend/database/seed/README.md). Seeders run only in the
`Development` environment with `Database:SeedDevelopmentData=true`, and are idempotent.
