# Data dictionary

Source of truth: the `InitialCreate` migrations and model snapshots (EF Core 10.0.16). Regenerate this page when a
migration changes a table. "Sensitive" flags data that must not be logged or exposed beyond its documented use.

Conventions: timestamps are `datetimeoffset(7)` in UTC; money is `decimal(19,4)`;
`rowversion` columns are maintained by SQL Server (EF renders them as `NULL`able in DDL, but SQL Server always
populates them).

## Schema `transactions` (owner: TransactionManagementDbContext)

Columns are in the [ERD](ERD.md); these are the rules behind them.

| Table | Rules enforced by the database |
|---|---|
| `LedgerAccounts` | `CK_LedgerAccounts_Balance`: customer balance present and ≥ 0, internal balance `NULL`. 16 internal accounts (`CASH`, `CLEARING`, `FX`, `OPENING` × 4 currencies) are seeded |
| `Transactions` | Unique `Reference`, `(InitiatedBy, IdempotencyKey)`, `(ExternalId, Type)`. Checks: amounts > 0, at least one account and never the same twice, failure code exactly when failed. Type: 1 Deposit, 2 Withdrawal, 3 Transfer, 4 Reversal, 5 InterbankTransfer, 6 InterbankReturn, 7 OpeningBalance. Status: 1 Initiated, 2 Processing, 3 Completed, 4 Failed, 5 Reversed |
| `LedgerEntries` | Append-only (trigger). Amount > 0; foreign keys to the transaction and ledger account |
| `TransactionReversals` | Append-only. A transaction can be the original once and the reversal once |
| `TransactionAuditLogs` | Append-only |
| `TransactionLimits` | One row per type (1–3) and currency; daily ≥ per transaction > 0 |

`SourceAccountMasked` and `DestinationAccountMasked` hold masked numbers only. Descriptions are free text: treat as personal data.

## Schema `account` (owner: AccountManagementDbContext)

### `account.AccountTypes`: reference data

| Column | Type | Null | Description |
|---|---|---|---|
| `Code` | `varchar(20)` | no | **PK.** Business code (`SAVINGS`, `CURRENT`, `SALARY`). |
| `Name` | `nvarchar(100)` | no | Display name. **Unique** (`IX_AccountTypes_Name`). |
| `Category` | `tinyint` | no | `AccountCategory`: 1 Savings, 2 Current, 3 Salary. `CK_AccountTypes_Category` (1–3). |
| `IsActive` | `bit` | no | Inactive types cannot be used for new accounts. |

Seeded by migration (`HasData`); see [database design](database-design.md#reference-data).

### `account.BankAccounts`: account aggregate root

| Column | Type | Null | Description |
|---|---|---|---|
| `Id` | `uniqueidentifier` | no | **PK.** `AccountId`, GUID v7. Used in URLs and events. |
| `AccountNumber` | `char(12)` | no | **Sensitive.** 11-digit sequence value + Luhn check digit. **Unique** (`IX_BankAccounts_AccountNumber`). Returned in full only by `GET /accounts/{id}`; lists and create responses return the masked form (`********9012`). Never logged, never in integration events. |
| `CustomerId` | `uniqueidentifier` | no | Owning customer (logical reference to Customer Management, no FK). Indexed (`IX_BankAccounts_CustomerId`). **Personal-data link.** |
| `AccountTypeCode` | `varchar(20)` | no | **FK** → `AccountTypes.Code` (`ON DELETE NO ACTION`). Indexed. |
| `Currency` | `char(3)` | no | ISO 4217 code, upper case. `CK_BankAccounts_Currency` (`LEN = 3`); application allows USD, EUR, GBP, INR. |
| `BranchCode` | `varchar(10)` | no | Servicing branch, `^[A-Z0-9]{3,10}$`. Drives staff data scope. Index `IX_BankAccounts_BranchCode_Status` (`BranchCode, Status`). |
| `Status` | `tinyint` | no | `AccountStatus` 1 PendingApproval, 2 Active, 3 Frozen, 4 Closed, 5 Rejected. `CK_BankAccounts_Status`. |
| `RequestedBy` | `nvarchar(200)` | no | `sub` of the user who opened the account (maker). |
| `RequestedAtUtc` | `datetimeoffset(7)` | no | When the account was requested. |
| `ActivatedAtUtc` | `datetimeoffset(7)` | yes | Required unless status is 1 or 5 (`CK_BankAccounts_ActivatedAt`). |
| `ClosedAtUtc` | `datetimeoffset(7)` | yes | Set iff status is 4 (`CK_BankAccounts_ClosedAt`). |
| `LastModifiedAtUtc` | `datetimeoffset(7)` | no | Last state change. |
| `RowVersion` | `rowversion` | (server) | Optimistic concurrency token (shadow property). Conflict ⇒ HTTP 409. |

### `account.AccountStatusHistory`: lifecycle trail (part of the aggregate)

| Column | Type | Null | Description |
|---|---|---|---|
| `Id` | `uniqueidentifier` | no | **PK**, GUID v7. |
| `AccountId` | `uniqueidentifier` | no | **FK** → `BankAccounts.Id` (`ON DELETE NO ACTION`). Index `IX_AccountStatusHistory_AccountId_ChangedAtUtc`. |
| `FromStatus` | `tinyint` | yes | Previous status; `NULL` for the creation entry. `CK_AccountStatusHistory_FromStatus`. |
| `ToStatus` | `tinyint` | no | New status. `CK_AccountStatusHistory_ToStatus`. |
| `Reason` | `nvarchar(500)` | yes | Free-text reason (reject/freeze/close). Must not contain personal data. |
| `ChangedBy` | `nvarchar(200)` | no | `sub` of the acting user. |
| `ChangedAtUtc` | `datetimeoffset(7)` | no | When the transition happened. |

### `account.OutboxMessages`: transactional outbox

| Column | Type | Null | Description |
|---|---|---|---|
| `Id` | `uniqueidentifier` | no | **PK.** Message id (consumers use it for de-duplication). |
| `Type` | `nvarchar(300)` | no | Integration event type name; must be in the `IntegrationEventTypeRegistry` allow-list to be published. |
| `Content` | `nvarchar(max)` | no | JSON payload of the integration event (no account numbers). |
| `OccurredOnUtc` | `datetimeoffset(7)` | no | When the domain event was raised. |
| `CorrelationId` | `nvarchar(64)` | yes | Request correlation id, propagated to handlers. |
| `ProcessedOnUtc` | `datetimeoffset(7)` | yes | Set when published. Filtered index `IX_OutboxMessages_Unprocessed (OccurredOnUtc) WHERE ProcessedOnUtc IS NULL`. |
| `AttemptCount` | `int` | no | Publish attempts. `CK_OutboxMessages_AttemptCount` (≥ 0). Messages stop retrying at `Messaging:Outbox:MaxAttempts`. |
| `LastError` | `nvarchar(2000)` | yes | Last failure (truncated to 2000 characters). |

### `account.AccountNumberSequence`

`bigint` sequence, `START WITH 10000000001`, `INCREMENT BY 1`, `MAXVALUE 99999999999`, `NO CYCLE`.

### `account.__EFMigrationsHistory`

EF migrations history for this schema only (`MigrationId nvarchar(150)` PK, `ProductVersion nvarchar(32)`).

## Schema `identity` (owner: IdentityAccessDbContext)

Always bracket the schema name in SQL: `[identity]`.

### `identity.UserAccessProfiles`

| Column | Type | Null | Description |
|---|---|---|---|
| `Id` | `uniqueidentifier` | no | **PK.** |
| `SubjectId` | `nvarchar(200)` | no | IdP `sub` claim. **Unique** (`IX_UserAccessProfiles_SubjectId`). |
| `CustomerId` | `uniqueidentifier` | yes | Customer represented by a Customer-role user. Filtered index `IX_UserAccessProfiles_CustomerId WHERE CustomerId IS NOT NULL`. **Personal-data link.** |
| `IsActive` | `bit` | no | Inactive ⇒ no data scope. |
| `CreatedAtUtc` | `datetimeoffset(7)` | no | |
| `UpdatedAtUtc` | `datetimeoffset(7)` | yes | |
| `RowVersion` | `rowversion` | (server) | Concurrency token. |

### `identity.UserBranchAssignments`

| Column | Type | Null | Description |
|---|---|---|---|
| `ProfileId` | `uniqueidentifier` | no | **PK (1/2), FK** → `UserAccessProfiles.Id` `ON DELETE CASCADE`. |
| `BranchCode` | `varchar(10)` | no | **PK (2/2).** `CK_UserBranchAssignments_BranchCode` (`LEN` 3–10). |

### `identity.__EFMigrationsHistory`

As above, for the `identity` schema.

## Schema `customer` (owner: CustomerManagementDbContext)

Nothing here is deleted by the application: rows are ended, decided or superseded.

| Table | Holds | Constraints worth knowing |
|---|---|---|
| `Customers` | Profile, residential address, `CustomerNumber` (`C` and 8 digits from `CustomerNumberSequence`), `Status` (1 Prospect, 2 Active, 3 Suspended, 4 Closed), `KycStatus` (1 Pending, 2 Verified, 3 Rejected), `KycExpiresOn`, `HomeBranchCode`. **Personal data.** | Unique `CustomerNumber` and `NationalIdHash` |
| `CustomerAddresses` | Mailing addresses, current and past. **Personal data.** | One current per customer |
| `CustomerDocuments` | Category, type, last four characters of the number, expiry, file name and size, status, reviewer | Identity documents need an expiry date; a rejection needs a reason |
| `CustomerDocumentContents` | The file, AES-256-GCM encrypted. **Sensitive personal data.** | Same key as the document |
| `CustomerApplications` | Branch, channel, status (1 Submitted, 2 UnderReview, 3 InformationRequested, 4 Approved, 5 Rejected, 6 Withdrawn) | One open per customer |
| `CustomerApplicationHistory` | Every status change with actor and note | |
| `CustomerKycRecords` | Every KYC decision and its basis | Append-only |
| `CustomerRelationships` | Joint holders, with who ended it, when and why | One current row per account and customer |
| `CustomerNotifications` | What the bank decided, for the customer's bell: `Kind` (enum `NotificationKind`), `RelatedId`, `Detail` (last digits of an account or amount of a transfer), `ReadAtUtc` | Unique `SourceId` (the event), so nothing is announced twice |
| `CustomerAuditLogs` | Who did what and when, without personal data | Append-only |

## Schema `audit` (owner: AuditDbContext)

### `audit.AuditEntries`: append-only

| Column | Type | Null | Description |
|---|---|---|---|
| `Id` | `bigint IDENTITY` | no | **PK.** |
| `Action` | `nvarchar(200)` | no | Request type name, e.g. `CreateAccountCommand`. |
| `Module` | `nvarchar(100)` | no | Module derived from the request namespace (`AccountManagement`, or `Platform`). |
| `Outcome` | `tinyint` | no | 1 Succeeded, 2 Failed, 3 Denied (`CK_AuditEntries_Outcome`). |
| `ActorSubjectId` | `nvarchar(200)` | yes | `sub` of the caller. Index `IX_AuditEntries_ActorSubjectId_OccurredOnUtc`. |
| `ResourceId` | `nvarchar(100)` | yes | Affected resource id (e.g. account GUID), from `IAuditableRequest`. Index `IX_AuditEntries_Module_ResourceId` (`Module, ResourceId`). |
| `CorrelationId` | `nvarchar(64)` | yes | Request correlation id. |
| `OccurredOnUtc` | `datetimeoffset(7)` | no | Index `IX_AuditEntries_OccurredOnUtc`. |
| `FailureReason` | `nvarchar(200)` | yes | Exception type name or `forbidden`. Never a message containing data. |

### `audit.__EFMigrationsHistory`

As above, for the `audit` schema.
