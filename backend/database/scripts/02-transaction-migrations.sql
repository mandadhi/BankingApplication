IF OBJECT_ID(N'[transactions].[__EFMigrationsHistory]') IS NULL
BEGIN
    IF SCHEMA_ID(N'transactions') IS NULL EXEC(N'CREATE SCHEMA [transactions];');
    CREATE TABLE [transactions].[__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    IF SCHEMA_ID(N'transactions') IS NULL EXEC(N'CREATE SCHEMA [transactions];');
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    CREATE TABLE [transactions].[LedgerAccounts] (
        [Id] uniqueidentifier NOT NULL,
        [Kind] tinyint NOT NULL,
        [Code] varchar(20) NULL,
        [Currency] char(3) NOT NULL,
        [BranchCode] varchar(10) NULL,
        [Balance] decimal(19,4) NULL,
        [OpenedAtUtc] datetimeoffset(7) NOT NULL,
        [LastPostedAtUtc] datetimeoffset(7) NOT NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_LedgerAccounts] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_LedgerAccounts_Balance] CHECK (([Kind] = 1 AND [Balance] IS NOT NULL AND [Balance] >= 0) OR ([Kind] = 2 AND [Balance] IS NULL)),
        CONSTRAINT [CK_LedgerAccounts_Code] CHECK (([Kind] = 1 AND [Code] IS NULL AND [BranchCode] IS NOT NULL) OR ([Kind] = 2 AND [Code] IS NOT NULL))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    CREATE TABLE [transactions].[OutboxMessages] (
        [Id] uniqueidentifier NOT NULL,
        [Type] nvarchar(300) NOT NULL,
        [Content] nvarchar(max) NOT NULL,
        [OccurredOnUtc] datetimeoffset(7) NOT NULL,
        [CorrelationId] nvarchar(64) NULL,
        [ProcessedOnUtc] datetimeoffset(7) NULL,
        [AttemptCount] int NOT NULL,
        [LastError] nvarchar(2000) NULL,
        CONSTRAINT [PK_OutboxMessages] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_OutboxMessages_AttemptCount] CHECK ([AttemptCount] >= 0)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    CREATE TABLE [transactions].[TransactionLimits] (
        [Type] tinyint NOT NULL,
        [Currency] char(3) NOT NULL,
        [PerTransaction] decimal(19,4) NOT NULL,
        [Daily] decimal(19,4) NOT NULL,
        [UpdatedBy] nvarchar(200) NOT NULL,
        [UpdatedAtUtc] datetimeoffset(7) NOT NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_TransactionLimits] PRIMARY KEY ([Type], [Currency]),
        CONSTRAINT [CK_TransactionLimits_Amounts] CHECK ([PerTransaction] > 0 AND [Daily] >= [PerTransaction]),
        CONSTRAINT [CK_TransactionLimits_Type] CHECK ([Type] BETWEEN 1 AND 3)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    CREATE TABLE [transactions].[Transactions] (
        [Id] uniqueidentifier NOT NULL,
        [Reference] varchar(24) NOT NULL,
        [Type] tinyint NOT NULL,
        [Status] tinyint NOT NULL,
        [Channel] tinyint NOT NULL,
        [SourceAccountId] uniqueidentifier NULL,
        [SourceCustomerId] uniqueidentifier NULL,
        [SourceAccountMasked] varchar(40) NULL,
        [SourceBranchCode] varchar(10) NULL,
        [DestinationAccountId] uniqueidentifier NULL,
        [DestinationCustomerId] uniqueidentifier NULL,
        [DestinationAccountMasked] varchar(40) NULL,
        [DestinationBranchCode] varchar(10) NULL,
        [Amount] decimal(19,4) NOT NULL,
        [Currency] char(3) NOT NULL,
        [DestinationAmount] decimal(19,4) NOT NULL,
        [DestinationCurrency] char(3) NOT NULL,
        [Description] nvarchar(140) NULL,
        [InitiatedBy] nvarchar(200) NOT NULL,
        [InitiatedAtUtc] datetimeoffset(7) NOT NULL,
        [CompletedAtUtc] datetimeoffset(7) NULL,
        [FailureCode] varchar(60) NULL,
        [FailureReason] nvarchar(300) NULL,
        [IdempotencyKey] varchar(64) COLLATE Latin1_General_100_BIN2 NULL,
        [RequestHash] char(64) NULL,
        [ExternalId] uniqueidentifier NULL,
        [CorrelationId] nvarchar(64) NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_Transactions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Transactions_Accounts] CHECK (([SourceAccountId] IS NOT NULL OR [DestinationAccountId] IS NOT NULL) AND ([SourceAccountId] IS NULL OR [DestinationAccountId] IS NULL OR [SourceAccountId] <> [DestinationAccountId])),
        CONSTRAINT [CK_Transactions_Amount] CHECK ([Amount] > 0 AND [DestinationAmount] > 0),
        CONSTRAINT [CK_Transactions_Channel] CHECK ([Channel] BETWEEN 1 AND 4),
        CONSTRAINT [CK_Transactions_Failure] CHECK (([Status] = 4 AND [FailureCode] IS NOT NULL) OR ([Status] <> 4 AND [FailureCode] IS NULL)),
        CONSTRAINT [CK_Transactions_Status] CHECK ([Status] BETWEEN 1 AND 5),
        CONSTRAINT [CK_Transactions_Type] CHECK ([Type] BETWEEN 1 AND 7)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    CREATE TABLE [transactions].[LedgerEntries] (
        [Id] uniqueidentifier NOT NULL,
        [TransactionId] uniqueidentifier NOT NULL,
        [LineNumber] int NOT NULL,
        [LedgerAccountId] uniqueidentifier NOT NULL,
        [Direction] tinyint NOT NULL,
        [Amount] decimal(19,4) NOT NULL,
        [Currency] char(3) NOT NULL,
        [BalanceAfter] decimal(19,4) NULL,
        [Description] nvarchar(200) NOT NULL,
        [PostedBy] nvarchar(200) NOT NULL,
        [PostedAtUtc] datetimeoffset(7) NOT NULL,
        CONSTRAINT [PK_LedgerEntries] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_LedgerEntries_Amount] CHECK ([Amount] > 0),
        CONSTRAINT [CK_LedgerEntries_Direction] CHECK ([Direction] BETWEEN 1 AND 2),
        CONSTRAINT [FK_LedgerEntries_LedgerAccounts_LedgerAccountId] FOREIGN KEY ([LedgerAccountId]) REFERENCES [transactions].[LedgerAccounts] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_LedgerEntries_Transactions_TransactionId] FOREIGN KEY ([TransactionId]) REFERENCES [transactions].[Transactions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    CREATE TABLE [transactions].[TransactionAuditLogs] (
        [Id] uniqueidentifier NOT NULL,
        [Action] tinyint NOT NULL,
        [TransactionId] uniqueidentifier NULL,
        [Reference] varchar(24) NULL,
        [Actor] nvarchar(200) NOT NULL,
        [Details] nvarchar(1000) NULL,
        [CorrelationId] nvarchar(64) NULL,
        [OccurredAtUtc] datetimeoffset(7) NOT NULL,
        CONSTRAINT [PK_TransactionAuditLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TransactionAuditLogs_Transactions_TransactionId] FOREIGN KEY ([TransactionId]) REFERENCES [transactions].[Transactions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    CREATE TABLE [transactions].[TransactionReversals] (
        [Id] uniqueidentifier NOT NULL,
        [OriginalTransactionId] uniqueidentifier NOT NULL,
        [OriginalReference] varchar(24) NOT NULL,
        [ReversalTransactionId] uniqueidentifier NOT NULL,
        [ReversalReference] varchar(24) NOT NULL,
        [Reason] nvarchar(500) NOT NULL,
        [ReversedBy] nvarchar(200) NOT NULL,
        [ReversedAtUtc] datetimeoffset(7) NOT NULL,
        CONSTRAINT [PK_TransactionReversals] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TransactionReversals_Transactions_OriginalTransactionId] FOREIGN KEY ([OriginalTransactionId]) REFERENCES [transactions].[Transactions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TransactionReversals_Transactions_ReversalTransactionId] FOREIGN KEY ([ReversalTransactionId]) REFERENCES [transactions].[Transactions] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Balance', N'BranchCode', N'Code', N'Currency', N'Kind', N'LastPostedAtUtc', N'OpenedAtUtc') AND [object_id] = OBJECT_ID(N'[transactions].[LedgerAccounts]'))
        SET IDENTITY_INSERT [transactions].[LedgerAccounts] ON;
    EXEC(N'INSERT INTO [transactions].[LedgerAccounts] ([Id], [Balance], [BranchCode], [Code], [Currency], [Kind], [LastPostedAtUtc], [OpenedAtUtc])
    VALUES (''00000000-0000-0000-0001-000000000001'', NULL, NULL, ''CASH-USD'', ''USD'', CAST(2 AS tinyint), ''2026-01-01T00:00:00.0000000+00:00'', ''2026-01-01T00:00:00.0000000+00:00''),
    (''00000000-0000-0000-0001-000000000002'', NULL, NULL, ''CASH-EUR'', ''EUR'', CAST(2 AS tinyint), ''2026-01-01T00:00:00.0000000+00:00'', ''2026-01-01T00:00:00.0000000+00:00''),
    (''00000000-0000-0000-0001-000000000003'', NULL, NULL, ''CASH-GBP'', ''GBP'', CAST(2 AS tinyint), ''2026-01-01T00:00:00.0000000+00:00'', ''2026-01-01T00:00:00.0000000+00:00''),
    (''00000000-0000-0000-0001-000000000004'', NULL, NULL, ''CASH-INR'', ''INR'', CAST(2 AS tinyint), ''2026-01-01T00:00:00.0000000+00:00'', ''2026-01-01T00:00:00.0000000+00:00''),
    (''00000000-0000-0000-0002-000000000001'', NULL, NULL, ''CLEARING-USD'', ''USD'', CAST(2 AS tinyint), ''2026-01-01T00:00:00.0000000+00:00'', ''2026-01-01T00:00:00.0000000+00:00''),
    (''00000000-0000-0000-0002-000000000002'', NULL, NULL, ''CLEARING-EUR'', ''EUR'', CAST(2 AS tinyint), ''2026-01-01T00:00:00.0000000+00:00'', ''2026-01-01T00:00:00.0000000+00:00''),
    (''00000000-0000-0000-0002-000000000003'', NULL, NULL, ''CLEARING-GBP'', ''GBP'', CAST(2 AS tinyint), ''2026-01-01T00:00:00.0000000+00:00'', ''2026-01-01T00:00:00.0000000+00:00''),
    (''00000000-0000-0000-0002-000000000004'', NULL, NULL, ''CLEARING-INR'', ''INR'', CAST(2 AS tinyint), ''2026-01-01T00:00:00.0000000+00:00'', ''2026-01-01T00:00:00.0000000+00:00''),
    (''00000000-0000-0000-0003-000000000001'', NULL, NULL, ''FX-USD'', ''USD'', CAST(2 AS tinyint), ''2026-01-01T00:00:00.0000000+00:00'', ''2026-01-01T00:00:00.0000000+00:00''),
    (''00000000-0000-0000-0003-000000000002'', NULL, NULL, ''FX-EUR'', ''EUR'', CAST(2 AS tinyint), ''2026-01-01T00:00:00.0000000+00:00'', ''2026-01-01T00:00:00.0000000+00:00''),
    (''00000000-0000-0000-0003-000000000003'', NULL, NULL, ''FX-GBP'', ''GBP'', CAST(2 AS tinyint), ''2026-01-01T00:00:00.0000000+00:00'', ''2026-01-01T00:00:00.0000000+00:00''),
    (''00000000-0000-0000-0003-000000000004'', NULL, NULL, ''FX-INR'', ''INR'', CAST(2 AS tinyint), ''2026-01-01T00:00:00.0000000+00:00'', ''2026-01-01T00:00:00.0000000+00:00''),
    (''00000000-0000-0000-0004-000000000001'', NULL, NULL, ''OPENING-USD'', ''USD'', CAST(2 AS tinyint), ''2026-01-01T00:00:00.0000000+00:00'', ''2026-01-01T00:00:00.0000000+00:00''),
    (''00000000-0000-0000-0004-000000000002'', NULL, NULL, ''OPENING-EUR'', ''EUR'', CAST(2 AS tinyint), ''2026-01-01T00:00:00.0000000+00:00'', ''2026-01-01T00:00:00.0000000+00:00''),
    (''00000000-0000-0000-0004-000000000003'', NULL, NULL, ''OPENING-GBP'', ''GBP'', CAST(2 AS tinyint), ''2026-01-01T00:00:00.0000000+00:00'', ''2026-01-01T00:00:00.0000000+00:00''),
    (''00000000-0000-0000-0004-000000000004'', NULL, NULL, ''OPENING-INR'', ''INR'', CAST(2 AS tinyint), ''2026-01-01T00:00:00.0000000+00:00'', ''2026-01-01T00:00:00.0000000+00:00'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Balance', N'BranchCode', N'Code', N'Currency', N'Kind', N'LastPostedAtUtc', N'OpenedAtUtc') AND [object_id] = OBJECT_ID(N'[transactions].[LedgerAccounts]'))
        SET IDENTITY_INSERT [transactions].[LedgerAccounts] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Currency', N'Type', N'Daily', N'PerTransaction', N'UpdatedAtUtc', N'UpdatedBy') AND [object_id] = OBJECT_ID(N'[transactions].[TransactionLimits]'))
        SET IDENTITY_INSERT [transactions].[TransactionLimits] ON;
    EXEC(N'INSERT INTO [transactions].[TransactionLimits] ([Currency], [Type], [Daily], [PerTransaction], [UpdatedAtUtc], [UpdatedBy])
    VALUES (''EUR'', CAST(1 AS tinyint), 5000000.0, 1000000.0, ''2026-01-01T00:00:00.0000000+00:00'', N''system''),
    (''GBP'', CAST(1 AS tinyint), 5000000.0, 1000000.0, ''2026-01-01T00:00:00.0000000+00:00'', N''system''),
    (''INR'', CAST(1 AS tinyint), 5000000.0, 1000000.0, ''2026-01-01T00:00:00.0000000+00:00'', N''system''),
    (''USD'', CAST(1 AS tinyint), 5000000.0, 1000000.0, ''2026-01-01T00:00:00.0000000+00:00'', N''system''),
    (''EUR'', CAST(2 AS tinyint), 2000000.0, 1000000.0, ''2026-01-01T00:00:00.0000000+00:00'', N''system''),
    (''GBP'', CAST(2 AS tinyint), 2000000.0, 1000000.0, ''2026-01-01T00:00:00.0000000+00:00'', N''system''),
    (''INR'', CAST(2 AS tinyint), 2000000.0, 1000000.0, ''2026-01-01T00:00:00.0000000+00:00'', N''system''),
    (''USD'', CAST(2 AS tinyint), 2000000.0, 1000000.0, ''2026-01-01T00:00:00.0000000+00:00'', N''system''),
    (''EUR'', CAST(3 AS tinyint), 50000.0, 50000.0, ''2026-01-01T00:00:00.0000000+00:00'', N''system''),
    (''GBP'', CAST(3 AS tinyint), 50000.0, 50000.0, ''2026-01-01T00:00:00.0000000+00:00'', N''system''),
    (''INR'', CAST(3 AS tinyint), 50000.0, 50000.0, ''2026-01-01T00:00:00.0000000+00:00'', N''system''),
    (''USD'', CAST(3 AS tinyint), 50000.0, 50000.0, ''2026-01-01T00:00:00.0000000+00:00'', N''system'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Currency', N'Type', N'Daily', N'PerTransaction', N'UpdatedAtUtc', N'UpdatedBy') AND [object_id] = OBJECT_ID(N'[transactions].[TransactionLimits]'))
        SET IDENTITY_INSERT [transactions].[TransactionLimits] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_LedgerAccounts_Code] ON [transactions].[LedgerAccounts] ([Code]) WHERE [Code] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_LedgerEntries_LedgerAccountId_PostedAtUtc] ON [transactions].[LedgerEntries] ([LedgerAccountId], [PostedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_LedgerEntries_TransactionId_LineNumber] ON [transactions].[LedgerEntries] ([TransactionId], [LineNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_Unprocessed] ON [transactions].[OutboxMessages] ([OccurredOnUtc]) WHERE [ProcessedOnUtc] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_TransactionAuditLogs_OccurredAtUtc] ON [transactions].[TransactionAuditLogs] ([OccurredAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_TransactionAuditLogs_TransactionId_OccurredAtUtc] ON [transactions].[TransactionAuditLogs] ([TransactionId], [OccurredAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TransactionReversals_OriginalTransactionId] ON [transactions].[TransactionReversals] ([OriginalTransactionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TransactionReversals_ReversalTransactionId] ON [transactions].[TransactionReversals] ([ReversalTransactionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Transactions_DestinationAccountId_InitiatedAtUtc] ON [transactions].[Transactions] ([DestinationAccountId], [InitiatedAtUtc]) INCLUDE ([Type], [Status], [Amount]) WHERE [DestinationAccountId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Transactions_DestinationBranchCode_InitiatedAtUtc] ON [transactions].[Transactions] ([DestinationBranchCode], [InitiatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Transactions_DestinationCustomerId_InitiatedAtUtc] ON [transactions].[Transactions] ([DestinationCustomerId], [InitiatedAtUtc]) WHERE [DestinationCustomerId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Transactions_ExternalId_Type] ON [transactions].[Transactions] ([ExternalId], [Type]) WHERE [ExternalId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Transactions_InitiatedAtUtc] ON [transactions].[Transactions] ([InitiatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Transactions_InitiatedBy_IdempotencyKey] ON [transactions].[Transactions] ([InitiatedBy], [IdempotencyKey]) WHERE [IdempotencyKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Transactions_Reference] ON [transactions].[Transactions] ([Reference]);
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Transactions_SourceAccountId_InitiatedAtUtc] ON [transactions].[Transactions] ([SourceAccountId], [InitiatedAtUtc]) INCLUDE ([Type], [Status], [Amount]) WHERE [SourceAccountId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Transactions_SourceBranchCode_InitiatedAtUtc] ON [transactions].[Transactions] ([SourceBranchCode], [InitiatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Transactions_SourceCustomerId_InitiatedAtUtc] ON [transactions].[Transactions] ([SourceCustomerId], [InitiatedAtUtc]) WHERE [SourceCustomerId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    EXEC(N'CREATE TRIGGER [transactions].[TR_LedgerEntries_AppendOnly] ON [transactions].[LedgerEntries] INSTEAD OF UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        THROW 51000, N''Rows in this table are append-only. Post a compensating transaction instead.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    EXEC(N'CREATE TRIGGER [transactions].[TR_TransactionReversals_AppendOnly] ON [transactions].[TransactionReversals] INSTEAD OF UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        THROW 51000, N''Rows in this table are append-only. Post a compensating transaction instead.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    EXEC(N'CREATE TRIGGER [transactions].[TR_TransactionAuditLogs_AppendOnly] ON [transactions].[TransactionAuditLogs] INSTEAD OF UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        THROW 51000, N''Rows in this table are append-only. Post a compensating transaction instead.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_InitialCreate'
)
BEGIN
    INSERT INTO [transactions].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261230060638_InitialCreate', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060811_ImportFundTransferLedger'
)
BEGIN
    IF OBJECT_ID(N'[transfer].[LedgerEntries]') IS NOT NULL AND OBJECT_ID(N'[transfer].[LedgerAccounts]') IS NOT NULL
        AND OBJECT_ID(N'[transfer].[Transfers]') IS NOT NULL AND OBJECT_ID(N'[account].[BankAccounts]') IS NOT NULL
    BEGIN
        DECLARE @now datetimeoffset(7) = SYSUTCDATETIME();

        -- Hold the old ledger still until the import commits.
        DECLARE @accounts int = (SELECT COUNT(*) FROM [transfer].[LedgerAccounts] WITH (TABLOCKX, HOLDLOCK));
        DECLARE @entries int = (SELECT COUNT(*) FROM [transfer].[LedgerEntries] WITH (TABLOCKX, HOLDLOCK));

        IF EXISTS (SELECT 1 FROM [transfer].[LedgerAccounts] l
                   LEFT JOIN (SELECT [AccountId], SUM([Amount]) AS [Total] FROM [transfer].[LedgerEntries] GROUP BY [AccountId]) e ON e.[AccountId] = l.[AccountId]
                   WHERE l.[Balance] <> ISNULL(e.[Total], 0))
            THROW 51010, N'Ledger import stopped: a balance does not equal the sum of its entries.', 1;
        IF EXISTS (SELECT 1 FROM [transfer].[LedgerAccounts] l WHERE NOT EXISTS (SELECT 1 FROM [account].[BankAccounts] b WHERE b.[Id] = l.[AccountId]))
            THROW 51011, N'Ledger import stopped: a ledger account has no bank account.', 1;
        IF EXISTS (SELECT 1 FROM [transfer].[LedgerEntries] e WHERE NOT EXISTS (SELECT 1 FROM [transactions].[LedgerAccounts] i WHERE i.[Code] = 'CASH-' + e.[Currency]))
            THROW 51012, N'Ledger import stopped: an entry uses an unsupported currency.', 1;
        IF EXISTS (SELECT 1 FROM [transfer].[LedgerEntries] e
                   WHERE e.[Kind] = 4 AND (SELECT COUNT(*) FROM [transfer].[LedgerEntries] o WHERE o.[TransferId] = e.[TransferId] AND o.[Kind] = 5) <> 1)
           OR EXISTS (SELECT 1 FROM [transfer].[LedgerEntries] e
                      WHERE e.[Kind] = 5 AND (SELECT COUNT(*) FROM [transfer].[LedgerEntries] i WHERE i.[TransferId] = e.[TransferId] AND i.[Kind] = 4) <> 1)
           OR EXISTS (SELECT 1 FROM [transfer].[LedgerEntries] e
                      WHERE e.[Kind] = 7 AND (SELECT COUNT(*) FROM [transfer].[LedgerEntries] o WHERE o.[TransferId] = e.[TransferId] AND o.[Kind] = 6 AND o.[Amount] = -e.[Amount] AND o.[AccountId] = e.[AccountId]) <> 1)
            THROW 51013, N'Ledger import stopped: a transfer is missing one of its entries.', 1;

        INSERT INTO [transactions].[LedgerAccounts] ([Id], [Kind], [Currency], [BranchCode], [Balance], [OpenedAtUtc], [LastPostedAtUtc])
        SELECT [AccountId], 1, [Currency], [BranchCode], [Balance], [OpenedAtUtc], [LastPostedAtUtc] FROM [transfer].[LedgerAccounts];

        -- One transaction per entry, except that both sides of an internal transfer share one.
        SELECT e.[Id] AS [EntryId], i.[Id] AS [InEntryId], NEWID() AS [TransactionId],
               'TXN' + CONVERT(char(6), e.[PostedAtUtc], 12) + LEFT(REPLACE(CONVERT(char(36), NEWID()), '-', ''), 10) AS [Reference],
               e.[Kind], e.[TransferId], e.[AccountId], i.[AccountId] AS [InAccountId],
               ABS(e.[Amount]) AS [Amount], e.[Currency], ISNULL(i.[Amount], ABS(e.[Amount])) AS [InAmount], ISNULL(i.[Currency], e.[Currency]) AS [InCurrency],
               e.[BalanceAfter], i.[BalanceAfter] AS [InBalanceAfter], e.[Description], i.[Description] AS [InDescription], e.[PostedBy], e.[PostedAtUtc]
        INTO #Import
        FROM [transfer].[LedgerEntries] e
        LEFT JOIN [transfer].[LedgerEntries] i ON e.[Kind] = 5 AND i.[Kind] = 4 AND i.[TransferId] = e.[TransferId]
        WHERE e.[Kind] <> 4;

        INSERT INTO [transactions].[Transactions]
            ([Id], [Reference], [Type], [Status], [Channel],
             [SourceAccountId], [SourceCustomerId], [SourceAccountMasked], [SourceBranchCode],
             [DestinationAccountId], [DestinationCustomerId], [DestinationAccountMasked], [DestinationBranchCode],
             [Amount], [Currency], [DestinationAmount], [DestinationCurrency], [Description], [InitiatedBy], [InitiatedAtUtc], [CompletedAtUtc], [ExternalId])
        SELECT m.[TransactionId], m.[Reference],
               CASE m.[Kind] WHEN 1 THEN 7 WHEN 2 THEN 1 WHEN 3 THEN 2 WHEN 5 THEN 3 WHEN 6 THEN 5 ELSE 6 END,
               CASE WHEN m.[Kind] = 6 AND EXISTS (SELECT 1 FROM #Import r WHERE r.[Kind] = 7 AND r.[TransferId] = m.[TransferId]) THEN 5 ELSE 3 END,
               CASE m.[Kind] WHEN 1 THEN 4 WHEN 2 THEN 1 WHEN 3 THEN 1 WHEN 5 THEN 2 ELSE 3 END,
               s.[Id], s.[CustomerId], CASE WHEN s.[Id] IS NOT NULL THEN REPLICATE('*', LEN(s.[AccountNumber]) - 4) + RIGHT(RTRIM(s.[AccountNumber]), 4) END, s.[BranchCode],
               d.[Id], d.[CustomerId], CASE WHEN d.[Id] IS NOT NULL THEN REPLICATE('*', LEN(d.[AccountNumber]) - 4) + RIGHT(RTRIM(d.[AccountNumber]), 4) END, d.[BranchCode],
               m.[Amount], m.[Currency], m.[InAmount], m.[InCurrency],
               CASE WHEN m.[TransferId] IS NULL THEN LEFT(m.[Description], 140) ELSE t.[Remarks] END,
               m.[PostedBy], m.[PostedAtUtc], m.[PostedAtUtc], m.[TransferId]
        FROM #Import m
        LEFT JOIN [account].[BankAccounts] s ON m.[Kind] IN (3, 5, 6) AND s.[Id] = m.[AccountId]
        LEFT JOIN [account].[BankAccounts] d ON d.[Id] = CASE WHEN m.[Kind] IN (1, 2, 7) THEN m.[AccountId] WHEN m.[Kind] = 5 THEN m.[InAccountId] END
        LEFT JOIN [transfer].[Transfers] t ON t.[Id] = m.[TransferId];

        -- The customers' entries, unchanged.
        INSERT INTO [transactions].[LedgerEntries]
            ([Id], [TransactionId], [LineNumber], [LedgerAccountId], [Direction], [Amount], [Currency], [BalanceAfter], [Description], [PostedBy], [PostedAtUtc])
        SELECT [EntryId], [TransactionId], CASE WHEN [Kind] IN (1, 2, 7) THEN 2 ELSE 1 END, [AccountId],
               CASE WHEN [Kind] IN (1, 2, 7) THEN 2 ELSE 1 END, [Amount], [Currency], [BalanceAfter], [Description], [PostedBy], [PostedAtUtc]
        FROM #Import
        UNION ALL
        SELECT [InEntryId], [TransactionId], CASE WHEN [Currency] = [InCurrency] THEN 2 ELSE 4 END, [InAccountId],
               2, [InAmount], [InCurrency], [InBalanceAfter], [InDescription], [PostedBy], [PostedAtUtc]
        FROM #Import WHERE [Kind] = 5;

        -- The bank's side: opening balances, cash and clearing.
        INSERT INTO [transactions].[LedgerEntries]
            ([Id], [TransactionId], [LineNumber], [LedgerAccountId], [Direction], [Amount], [Currency], [Description], [PostedBy], [PostedAtUtc])
        SELECT NEWID(), m.[TransactionId], CASE WHEN m.[Kind] IN (1, 2, 7) THEN 1 ELSE 2 END, i.[Id],
               CASE WHEN m.[Kind] IN (1, 2, 7) THEN 1 ELSE 2 END, m.[Amount], m.[Currency], m.[Description], m.[PostedBy], m.[PostedAtUtc]
        FROM #Import m
        JOIN [transactions].[LedgerAccounts] i ON i.[Code] = CASE m.[Kind] WHEN 1 THEN 'OPENING-' WHEN 2 THEN 'CASH-' WHEN 3 THEN 'CASH-' ELSE 'CLEARING-' END + m.[Currency]
        WHERE m.[Kind] <> 5;

        -- The bank's currency position for transfers that converted money.
        INSERT INTO [transactions].[LedgerEntries]
            ([Id], [TransactionId], [LineNumber], [LedgerAccountId], [Direction], [Amount], [Currency], [Description], [PostedBy], [PostedAtUtc])
        SELECT NEWID(), m.[TransactionId], v.[Line], i.[Id], v.[Direction], v.[Amount], v.[Currency], v.[Description], m.[PostedBy], m.[PostedAtUtc]
        FROM #Import m
        CROSS APPLY (VALUES (2, 2, m.[Amount], m.[Currency], m.[Description]), (3, 1, m.[InAmount], m.[InCurrency], m.[InDescription])) v ([Line], [Direction], [Amount], [Currency], [Description])
        JOIN [transactions].[LedgerAccounts] i ON i.[Code] = 'FX-' + v.[Currency]
        WHERE m.[Kind] = 5 AND m.[Currency] <> m.[InCurrency];

        INSERT INTO [transactions].[TransactionReversals]
            ([Id], [OriginalTransactionId], [OriginalReference], [ReversalTransactionId], [ReversalReference], [Reason], [ReversedBy], [ReversedAtUtc])
        SELECT NEWID(), o.[TransactionId], o.[Reference], r.[TransactionId], r.[Reference], r.[Description], r.[PostedBy], r.[PostedAtUtc]
        FROM #Import r JOIN #Import o ON o.[TransferId] = r.[TransferId] AND o.[Kind] = 6
        WHERE r.[Kind] = 7;

        IF @entries <> (SELECT COUNT(*) FROM [transactions].[LedgerEntries] WHERE [BalanceAfter] IS NOT NULL)
           OR @accounts <> (SELECT COUNT(*) FROM [transactions].[LedgerAccounts] WHERE [Kind] = 1)
           OR EXISTS (SELECT 1 FROM [transactions].[LedgerEntries] GROUP BY [TransactionId], [Currency]
                      HAVING SUM(CASE WHEN [Direction] = 2 THEN [Amount] ELSE -[Amount] END) <> 0)
           OR EXISTS (SELECT 1 FROM [transactions].[LedgerAccounts] a
                      LEFT JOIN (SELECT [LedgerAccountId], SUM(CASE WHEN [Direction] = 2 THEN [Amount] ELSE -[Amount] END) AS [Total]
                                 FROM [transactions].[LedgerEntries] GROUP BY [LedgerAccountId]) e ON e.[LedgerAccountId] = a.[Id]
                      WHERE a.[Kind] = 1 AND a.[Balance] <> ISNULL(e.[Total], 0))
            THROW 51014, N'Ledger import stopped: the imported ledger does not match the original.', 1;

        IF @entries > 0
            INSERT INTO [transactions].[TransactionAuditLogs] ([Id], [Action], [Actor], [Details], [OccurredAtUtc])
            VALUES (NEWID(), 5, N'migration', CONCAT(N'Imported ', @entries, N' entries of ', @accounts, N' accounts from the Fund Transfer ledger.'), @now);

        DROP TABLE #Import;
    END;
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060811_ImportFundTransferLedger'
)
BEGIN
    IF OBJECT_ID(N'[settings].[BankSettings]') IS NOT NULL
    BEGIN
        UPDATE l SET [PerTransaction] = v.[Amount], [Daily] = v.[Amount], [UpdatedBy] = s.[UpdatedBy], [UpdatedAtUtc] = s.[UpdatedAtUtc]
        FROM [transactions].[TransactionLimits] l
        CROSS JOIN [settings].[BankSettings] s
        CROSS APPLY (SELECT TRY_CONVERT(decimal(19,4), s.[Value]) AS [Amount]) v
        WHERE l.[Type] = 3 AND s.[Key] = N'transfers.dailyLimit' AND v.[Amount] > 0;
    END;
END;

IF NOT EXISTS (
    SELECT * FROM [transactions].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060811_ImportFundTransferLedger'
)
BEGIN
    INSERT INTO [transactions].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261230060811_ImportFundTransferLedger', N'10.0.16');
END;

COMMIT;
GO

