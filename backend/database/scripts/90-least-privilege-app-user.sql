/*
  Least-privilege runtime principal for BankingPlatform.Api (template).

  Run with sqlcmd variables; no credentials are stored in this file:
    sqlcmd -S <server> -d <database> -v AppLogin="banking_api" AppPassword="<from your secret store>" -i 90-least-privilege-app-user.sql

  The runtime principal cannot change schema. Apply migrations from a separate,
  short-lived deployment principal (db_ddladmin) using the 0x-*-migrations.sql scripts,
  and set Database__ApplyMigrationsOnStartup=false for the API.
  Prefer Microsoft Entra / managed identity over SQL logins where available.
*/
SET NOCOUNT ON;

IF SUSER_ID(N'$(AppLogin)') IS NULL
    EXEC(N'CREATE LOGIN [$(AppLogin)] WITH PASSWORD = N''$(AppPassword)'', CHECK_POLICY = ON, CHECK_EXPIRATION = OFF;');
IF USER_ID(N'$(AppLogin)') IS NULL
    EXEC(N'CREATE USER [$(AppLogin)] FOR LOGIN [$(AppLogin)];');

-- Account Management: owns its data; no DELETE (accounts are closed, never deleted).
GRANT SELECT, INSERT, UPDATE ON SCHEMA::[account] TO [$(AppLogin)];
-- NEXT VALUE FOR requires UPDATE on the sequence (covered by the schema grant; explicit for clarity).
GRANT UPDATE ON OBJECT::[account].[AccountNumberSequence] TO [$(AppLogin)];

-- Identity access profiles are administered by the bank's identity process, read-only at runtime.
GRANT SELECT ON SCHEMA::[identity] TO [$(AppLogin)];

-- Transaction Management: posted entries, reversals and audit rows are append-only; nothing is ever deleted.
GRANT SELECT, INSERT, UPDATE ON SCHEMA::[transactions] TO [$(AppLogin)];
DENY DELETE ON SCHEMA::[transactions] TO [$(AppLogin)];
DENY UPDATE ON OBJECT::[transactions].[LedgerEntries] TO [$(AppLogin)];
DENY UPDATE ON OBJECT::[transactions].[TransactionReversals] TO [$(AppLogin)];
DENY UPDATE ON OBJECT::[transactions].[TransactionAuditLogs] TO [$(AppLogin)];

-- Customer Management: nothing is ever deleted; decisions, history, files and audit rows are append-only.
GRANT SELECT, INSERT, UPDATE ON SCHEMA::[customer] TO [$(AppLogin)];
GRANT UPDATE ON OBJECT::[customer].[CustomerNumberSequence] TO [$(AppLogin)];
DENY DELETE ON SCHEMA::[customer] TO [$(AppLogin)];
DENY UPDATE ON OBJECT::[customer].[CustomerKycRecords] TO [$(AppLogin)];
DENY UPDATE ON OBJECT::[customer].[CustomerApplicationHistory] TO [$(AppLogin)];
DENY UPDATE ON OBJECT::[customer].[CustomerDocumentContents] TO [$(AppLogin)];
DENY UPDATE ON OBJECT::[customer].[CustomerAuditLogs] TO [$(AppLogin)];

-- Audit trail is append-only for the application; auditors read it through the API.
GRANT SELECT, INSERT ON SCHEMA::[audit] TO [$(AppLogin)];
DENY UPDATE, DELETE ON SCHEMA::[audit] TO [$(AppLogin)];
GO
