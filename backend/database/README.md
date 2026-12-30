# Database

SQL Server, one database, one **schema per module**. Each schema is owned by exactly one EF Core `DbContext`,
which also keeps its own migrations history table inside that schema.

| Schema | Owner (DbContext) | Project |
|---|---|---|
| `identity` | `IdentityAccessDbContext` | `src/Platform/Banking.Platform.Identity` |
| `audit` | `AuditDbContext` | `src/Platform/Banking.Platform.Audit` |
| `account` | `AccountManagementDbContext` | `src/Modules/AccountManagement/...Infrastructure` |
| `customer` | `CustomerManagementDbContext` | `src/Modules/CustomerManagement/...Infrastructure` |
| `transactions` | `TransactionManagementDbContext` | `src/Modules/TransactionManagement/...Infrastructure` |
| `transfer` | `FundTransferDbContext` | `src/Modules/FundTransfer/...Infrastructure` |

`identity` is a reserved word in T-SQL: always bracket it (`[identity]`) in hand-written SQL.

## Contents

- `scripts/00-identity-migrations.sql`, `00-audit-migrations.sql`, `01-account-migrations.sql`,
  `01-customer-migrations.sql`,
  `02-transaction-migrations.sql`, `03-fund-transfer-migrations.sql`: **generated**
  idempotent scripts (`dotnet ef migrations script --idempotent`). Regenerate after adding migrations; never edit by hand.
- `scripts/90-least-privilege-app-user.sql`: template for the runtime principal (no DDL, append-only audit).
- `seed/README.md`: how development data is seeded.

Apply in number order. `02` imports the ledger that Fund Transfer used to own: read
[upgrading](../../docs/03-architecture/transaction-management.md#upgrading-an-existing-database) first. Run `sqlcmd` with `-I`.

## Regenerating scripts

```bash
dotnet tool restore
dotnet build BankingPlatform.sln
dotnet ef migrations script --idempotent --no-build \
  -p src/Modules/AccountManagement/Banking.Modules.AccountManagement.Infrastructure \
  -s src/Modules/AccountManagement/Banking.Modules.AccountManagement.Infrastructure \
  -c AccountManagementDbContext -o database/scripts/01-account-migrations.sql
```

(Same pattern for `IdentityAccessDbContext` and `AuditDbContext` in their projects.)

## Adding a migration

```bash
dotnet ef migrations add <Name> \
  -p src/Modules/AccountManagement/Banking.Modules.AccountManagement.Infrastructure \
  -s src/Modules/AccountManagement/Banking.Modules.AccountManagement.Infrastructure \
  -c AccountManagementDbContext -o Persistence/Migrations
```

Design-time factories read `ConnectionStrings__BankingPlatform` from the environment and fall back to LocalDB.
See [docs/04-database/database-design.md](../docs/04-database/database-design.md).
