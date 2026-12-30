IF OBJECT_ID(N'[account].[__EFMigrationsHistory]') IS NULL
BEGIN
    IF SCHEMA_ID(N'account') IS NULL EXEC(N'CREATE SCHEMA [account];');
    CREATE TABLE [account].[__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [account].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102930_InitialCreate'
)
BEGIN
    IF SCHEMA_ID(N'account') IS NULL EXEC(N'CREATE SCHEMA [account];');
END;

IF NOT EXISTS (
    SELECT * FROM [account].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102930_InitialCreate'
)
BEGIN
    CREATE SEQUENCE [account].[AccountNumberSequence] START WITH 10000000001 INCREMENT BY 1 MAXVALUE 99999999999 NO CYCLE;
END;

IF NOT EXISTS (
    SELECT * FROM [account].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102930_InitialCreate'
)
BEGIN
    CREATE TABLE [account].[AccountTypes] (
        [Code] varchar(20) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Category] tinyint NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_AccountTypes] PRIMARY KEY ([Code]),
        CONSTRAINT [CK_AccountTypes_Category] CHECK ([Category] BETWEEN 1 AND 3)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [account].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102930_InitialCreate'
)
BEGIN
    CREATE TABLE [account].[OutboxMessages] (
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
    SELECT * FROM [account].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102930_InitialCreate'
)
BEGIN
    CREATE TABLE [account].[BankAccounts] (
        [Id] uniqueidentifier NOT NULL,
        [AccountNumber] char(12) NOT NULL,
        [CustomerId] uniqueidentifier NOT NULL,
        [AccountTypeCode] varchar(20) NOT NULL,
        [Currency] char(3) NOT NULL,
        [BranchCode] varchar(10) NOT NULL,
        [Status] tinyint NOT NULL,
        [RequestedBy] nvarchar(200) NOT NULL,
        [RequestedAtUtc] datetimeoffset(7) NOT NULL,
        [ActivatedAtUtc] datetimeoffset(7) NULL,
        [ClosedAtUtc] datetimeoffset(7) NULL,
        [LastModifiedAtUtc] datetimeoffset(7) NOT NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_BankAccounts] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_BankAccounts_ActivatedAt] CHECK ([Status] IN (1, 5) OR [ActivatedAtUtc] IS NOT NULL),
        CONSTRAINT [CK_BankAccounts_ClosedAt] CHECK (([Status] = 4 AND [ClosedAtUtc] IS NOT NULL) OR ([Status] <> 4 AND [ClosedAtUtc] IS NULL)),
        CONSTRAINT [CK_BankAccounts_Currency] CHECK (LEN([Currency]) = 3),
        CONSTRAINT [CK_BankAccounts_Status] CHECK ([Status] BETWEEN 1 AND 5),
        CONSTRAINT [FK_BankAccounts_AccountTypes_AccountTypeCode] FOREIGN KEY ([AccountTypeCode]) REFERENCES [account].[AccountTypes] ([Code]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [account].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102930_InitialCreate'
)
BEGIN
    CREATE TABLE [account].[AccountStatusHistory] (
        [Id] uniqueidentifier NOT NULL,
        [AccountId] uniqueidentifier NOT NULL,
        [FromStatus] tinyint NULL,
        [ToStatus] tinyint NOT NULL,
        [Reason] nvarchar(500) NULL,
        [ChangedBy] nvarchar(200) NOT NULL,
        [ChangedAtUtc] datetimeoffset(7) NOT NULL,
        CONSTRAINT [PK_AccountStatusHistory] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AccountStatusHistory_FromStatus] CHECK ([FromStatus] IS NULL OR [FromStatus] BETWEEN 1 AND 5),
        CONSTRAINT [CK_AccountStatusHistory_ToStatus] CHECK ([ToStatus] BETWEEN 1 AND 5),
        CONSTRAINT [FK_AccountStatusHistory_BankAccounts_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [account].[BankAccounts] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [account].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102930_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Code', N'Category', N'IsActive', N'Name') AND [object_id] = OBJECT_ID(N'[account].[AccountTypes]'))
        SET IDENTITY_INSERT [account].[AccountTypes] ON;
    EXEC(N'INSERT INTO [account].[AccountTypes] ([Code], [Category], [IsActive], [Name])
    VALUES (''CURRENT'', CAST(2 AS tinyint), CAST(1 AS bit), N''Current Account''),
    (''SALARY'', CAST(3 AS tinyint), CAST(1 AS bit), N''Salary Account''),
    (''SAVINGS'', CAST(1 AS tinyint), CAST(1 AS bit), N''Savings Account'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Code', N'Category', N'IsActive', N'Name') AND [object_id] = OBJECT_ID(N'[account].[AccountTypes]'))
        SET IDENTITY_INSERT [account].[AccountTypes] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [account].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102930_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AccountStatusHistory_AccountId_ChangedAtUtc] ON [account].[AccountStatusHistory] ([AccountId], [ChangedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [account].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102930_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AccountTypes_Name] ON [account].[AccountTypes] ([Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [account].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102930_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_BankAccounts_AccountNumber] ON [account].[BankAccounts] ([AccountNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [account].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102930_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_BankAccounts_AccountTypeCode] ON [account].[BankAccounts] ([AccountTypeCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [account].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102930_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_BankAccounts_BranchCode_Status] ON [account].[BankAccounts] ([BranchCode], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [account].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102930_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_BankAccounts_CustomerId] ON [account].[BankAccounts] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [account].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102930_InitialCreate'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_Unprocessed] ON [account].[OutboxMessages] ([OccurredOnUtc]) WHERE [ProcessedOnUtc] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [account].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102930_InitialCreate'
)
BEGIN
    INSERT INTO [account].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215102930_InitialCreate', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [account].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073338_AccountClosureRequests'
)
BEGIN
    CREATE TABLE [account].[AccountClosureRequests] (
        [Id] uniqueidentifier NOT NULL,
        [AccountId] uniqueidentifier NOT NULL,
        [Status] tinyint NOT NULL,
        [Reason] nvarchar(500) NOT NULL,
        [RequestedBy] nvarchar(200) NOT NULL,
        [RequestedAtUtc] datetimeoffset(7) NOT NULL,
        [DecidedBy] nvarchar(200) NULL,
        [DecidedAtUtc] datetimeoffset(7) NULL,
        [DecisionReason] nvarchar(500) NULL,
        CONSTRAINT [PK_AccountClosureRequests] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AccountClosureRequests_Decision] CHECK (([Status] = 1 AND [DecidedAtUtc] IS NULL) OR ([Status] <> 1 AND [DecidedAtUtc] IS NOT NULL AND [DecidedBy] IS NOT NULL)),
        CONSTRAINT [CK_AccountClosureRequests_Status] CHECK ([Status] BETWEEN 1 AND 4),
        CONSTRAINT [FK_AccountClosureRequests_BankAccounts_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [account].[BankAccounts] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [account].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073338_AccountClosureRequests'
)
BEGIN
    CREATE INDEX [IX_AccountClosureRequests_AccountId_RequestedAtUtc] ON [account].[AccountClosureRequests] ([AccountId], [RequestedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [account].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073338_AccountClosureRequests'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_AccountClosureRequests_Pending] ON [account].[AccountClosureRequests] ([AccountId]) WHERE [Status] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [account].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230073338_AccountClosureRequests'
)
BEGIN
    INSERT INTO [account].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261230073338_AccountClosureRequests', N'10.0.16');
END;

COMMIT;
GO

