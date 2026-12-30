IF OBJECT_ID(N'[transfer].[__EFMigrationsHistory]') IS NULL
BEGIN
    IF SCHEMA_ID(N'transfer') IS NULL EXEC(N'CREATE SCHEMA [transfer];');
    CREATE TABLE [transfer].[__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065807_InitialCreate'
)
BEGIN
    IF SCHEMA_ID(N'transfer') IS NULL EXEC(N'CREATE SCHEMA [transfer];');
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065807_InitialCreate'
)
BEGIN
    CREATE TABLE [transfer].[LedgerAccounts] (
        [AccountId] uniqueidentifier NOT NULL,
        [Currency] char(3) NOT NULL,
        [BranchCode] varchar(10) NOT NULL,
        [Balance] decimal(19,4) NOT NULL,
        [OpenedAtUtc] datetimeoffset(7) NOT NULL,
        [LastPostedAtUtc] datetimeoffset(7) NOT NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_LedgerAccounts] PRIMARY KEY ([AccountId]),
        CONSTRAINT [CK_LedgerAccounts_Balance] CHECK ([Balance] >= 0)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065807_InitialCreate'
)
BEGIN
    CREATE TABLE [transfer].[OutboxMessages] (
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
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065807_InitialCreate'
)
BEGIN
    CREATE TABLE [transfer].[Transfers] (
        [Id] uniqueidentifier NOT NULL,
        [Reference] varchar(20) NOT NULL,
        [Type] tinyint NOT NULL,
        [Status] tinyint NOT NULL,
        [SourceAccountId] uniqueidentifier NOT NULL,
        [SourceCustomerId] uniqueidentifier NOT NULL,
        [SourceAccountMasked] varchar(40) NOT NULL,
        [BranchCode] varchar(10) NOT NULL,
        [DestinationAccountId] uniqueidentifier NULL,
        [DestinationCustomerId] uniqueidentifier NULL,
        [DestinationBranchCode] varchar(10) NULL,
        [DestinationAccountMasked] varchar(40) NOT NULL,
        [BeneficiaryName] nvarchar(100) NULL,
        [BeneficiaryAccountNumber] varchar(34) NULL,
        [BankCode] varchar(11) NULL,
        [BankName] nvarchar(100) NULL,
        [Amount] decimal(19,4) NOT NULL,
        [Currency] char(3) NOT NULL,
        [Remarks] nvarchar(140) NULL,
        [InitiatedBy] nvarchar(200) NOT NULL,
        [InitiatedAtUtc] datetimeoffset(7) NOT NULL,
        [ReviewedBy] nvarchar(200) NULL,
        [ReviewedAtUtc] datetimeoffset(7) NULL,
        [ProcessingStartedAtUtc] datetimeoffset(7) NULL,
        [CompletedAtUtc] datetimeoffset(7) NULL,
        [FailureReason] nvarchar(500) NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_Transfers] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Transfers_Amount] CHECK ([Amount] > 0),
        CONSTRAINT [CK_Transfers_Destination] CHECK (([Type] = 1 AND [DestinationAccountId] IS NOT NULL) OR ([Type] = 2 AND [BeneficiaryAccountNumber] IS NOT NULL AND [BankCode] IS NOT NULL)),
        CONSTRAINT [CK_Transfers_Status] CHECK ([Status] BETWEEN 1 AND 6),
        CONSTRAINT [CK_Transfers_Type] CHECK ([Type] BETWEEN 1 AND 2)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065807_InitialCreate'
)
BEGIN
    CREATE TABLE [transfer].[LedgerEntries] (
        [Id] uniqueidentifier NOT NULL,
        [AccountId] uniqueidentifier NOT NULL,
        [Kind] tinyint NOT NULL,
        [Amount] decimal(19,4) NOT NULL,
        [Currency] char(3) NOT NULL,
        [BalanceAfter] decimal(19,4) NOT NULL,
        [BranchCode] varchar(10) NOT NULL,
        [Description] nvarchar(200) NOT NULL,
        [TransferId] uniqueidentifier NULL,
        [PostedBy] nvarchar(200) NOT NULL,
        [PostedAtUtc] datetimeoffset(7) NOT NULL,
        CONSTRAINT [PK_LedgerEntries] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_LedgerEntries_Amount] CHECK ([Amount] <> 0),
        CONSTRAINT [CK_LedgerEntries_Kind] CHECK ([Kind] BETWEEN 1 AND 7),
        CONSTRAINT [FK_LedgerEntries_LedgerAccounts_AccountId] FOREIGN KEY ([AccountId]) REFERENCES [transfer].[LedgerAccounts] ([AccountId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065807_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_LedgerEntries_AccountId_PostedAtUtc] ON [transfer].[LedgerEntries] ([AccountId], [PostedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065807_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_LedgerEntries_PostedAtUtc_Kind] ON [transfer].[LedgerEntries] ([PostedAtUtc], [Kind]);
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065807_InitialCreate'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_LedgerEntries_TransferId] ON [transfer].[LedgerEntries] ([TransferId]) WHERE [TransferId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065807_InitialCreate'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_Unprocessed] ON [transfer].[OutboxMessages] ([OccurredOnUtc]) WHERE [ProcessedOnUtc] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065807_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Transfers_BranchCode_Status] ON [transfer].[Transfers] ([BranchCode], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065807_InitialCreate'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Transfers_DestinationCustomerId_InitiatedAtUtc] ON [transfer].[Transfers] ([DestinationCustomerId], [InitiatedAtUtc]) WHERE [DestinationCustomerId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065807_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Transfers_Reference] ON [transfer].[Transfers] ([Reference]);
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065807_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Transfers_SourceAccountId_InitiatedAtUtc] ON [transfer].[Transfers] ([SourceAccountId], [InitiatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065807_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Transfers_SourceCustomerId_InitiatedAtUtc] ON [transfer].[Transfers] ([SourceCustomerId], [InitiatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065807_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Transfers_Status_ProcessingStartedAtUtc] ON [transfer].[Transfers] ([Status], [ProcessingStartedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065807_InitialCreate'
)
BEGIN
    INSERT INTO [transfer].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261221065807_InitialCreate', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221080324_CrossCurrencyAndPartnerBanks'
)
BEGIN
    ALTER TABLE [transfer].[Transfers] ADD [DestinationAmount] decimal(19,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221080324_CrossCurrencyAndPartnerBanks'
)
BEGIN
    ALTER TABLE [transfer].[Transfers] ADD [DestinationCurrency] char(3) NOT NULL DEFAULT '';
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221080324_CrossCurrencyAndPartnerBanks'
)
BEGIN
    ALTER TABLE [transfer].[Transfers] ADD [ExchangeRate] decimal(18,8) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221080324_CrossCurrencyAndPartnerBanks'
)
BEGIN
    CREATE TABLE [transfer].[ExchangeRates] (
        [Currency] char(3) NOT NULL,
        [UnitsPerBase] decimal(18,6) NOT NULL,
        [UpdatedBy] nvarchar(200) NOT NULL,
        [UpdatedAtUtc] datetimeoffset(7) NOT NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_ExchangeRates] PRIMARY KEY ([Currency]),
        CONSTRAINT [CK_ExchangeRates_Units] CHECK ([UnitsPerBase] > 0)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221080324_CrossCurrencyAndPartnerBanks'
)
BEGIN
    CREATE TABLE [transfer].[PartnerBanks] (
        [Code] varchar(11) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [IsEnabled] bit NOT NULL,
        CONSTRAINT [PK_PartnerBanks] PRIMARY KEY ([Code])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221080324_CrossCurrencyAndPartnerBanks'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Currency', N'UnitsPerBase', N'UpdatedAtUtc', N'UpdatedBy') AND [object_id] = OBJECT_ID(N'[transfer].[ExchangeRates]'))
        SET IDENTITY_INSERT [transfer].[ExchangeRates] ON;
    EXEC(N'INSERT INTO [transfer].[ExchangeRates] ([Currency], [UnitsPerBase], [UpdatedAtUtc], [UpdatedBy])
    VALUES (''EUR'', 0.92, ''2026-01-01T00:00:00.0000000+00:00'', N''system''),
    (''GBP'', 0.79, ''2026-01-01T00:00:00.0000000+00:00'', N''system''),
    (''INR'', 83.0, ''2026-01-01T00:00:00.0000000+00:00'', N''system''),
    (''USD'', 1.0, ''2026-01-01T00:00:00.0000000+00:00'', N''system'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Currency', N'UnitsPerBase', N'UpdatedAtUtc', N'UpdatedBy') AND [object_id] = OBJECT_ID(N'[transfer].[ExchangeRates]'))
        SET IDENTITY_INSERT [transfer].[ExchangeRates] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221080324_CrossCurrencyAndPartnerBanks'
)
BEGIN
    EXEC(N'UPDATE [transfer].[Transfers] SET [DestinationAmount] = [Amount], [DestinationCurrency] = [Currency], [ExchangeRate] = 1;');
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221080324_CrossCurrencyAndPartnerBanks'
)
BEGIN
    EXEC(N'ALTER TABLE [transfer].[Transfers] ADD CONSTRAINT [CK_Transfers_DestinationAmount] CHECK ([DestinationAmount] > 0)');
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221080324_CrossCurrencyAndPartnerBanks'
)
BEGIN
    EXEC(N'ALTER TABLE [transfer].[Transfers] ADD CONSTRAINT [CK_Transfers_ExchangeRate] CHECK ([ExchangeRate] > 0)');
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221080324_CrossCurrencyAndPartnerBanks'
)
BEGIN
    INSERT INTO [transfer].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261221080324_CrossCurrencyAndPartnerBanks', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_LedgerMovedToTransactionManagement'
)
BEGIN
    EXEC(N'CREATE TRIGGER [transfer].[TR_LedgerAccounts_Retired] ON [transfer].[LedgerAccounts] INSTEAD OF INSERT, UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        THROW 51001, N''This table is retired. The ledger is in the transactions schema.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_LedgerMovedToTransactionManagement'
)
BEGIN
    EXEC(N'CREATE TRIGGER [transfer].[TR_LedgerEntries_Retired] ON [transfer].[LedgerEntries] INSTEAD OF INSERT, UPDATE, DELETE AS
    BEGIN
        SET NOCOUNT ON;
        THROW 51001, N''This table is retired. The ledger is in the transactions schema.'', 1;
    END');
END;

IF NOT EXISTS (
    SELECT * FROM [transfer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230060638_LedgerMovedToTransactionManagement'
)
BEGIN
    INSERT INTO [transfer].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261230060638_LedgerMovedToTransactionManagement', N'10.0.16');
END;

COMMIT;
GO

