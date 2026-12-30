IF OBJECT_ID(N'[customer].[__EFMigrationsHistory]') IS NULL
BEGIN
    IF SCHEMA_ID(N'customer') IS NULL EXEC(N'CREATE SCHEMA [customer];');
    CREATE TABLE [customer].[__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065804_InitialCreate'
)
BEGIN
    IF SCHEMA_ID(N'customer') IS NULL EXEC(N'CREATE SCHEMA [customer];');
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065804_InitialCreate'
)
BEGIN
    CREATE TABLE [customer].[Customers] (
        [Id] uniqueidentifier NOT NULL,
        [FirstName] nvarchar(100) NOT NULL,
        [LastName] nvarchar(100) NOT NULL,
        [Email] nvarchar(254) NOT NULL,
        [Phone] nvarchar(20) NOT NULL,
        [DateOfBirth] date NOT NULL,
        [AddressLine] nvarchar(200) NOT NULL,
        [City] nvarchar(100) NOT NULL,
        [PostalCode] nvarchar(20) NOT NULL,
        [Country] nvarchar(100) NOT NULL,
        [Occupation] nvarchar(100) NOT NULL,
        [NationalIdHash] char(64) NOT NULL,
        [NationalIdLast4] varchar(4) NOT NULL,
        [KycStatus] tinyint NOT NULL,
        [CreatedAtUtc] datetimeoffset(7) NOT NULL,
        [UpdatedAtUtc] datetimeoffset(7) NOT NULL,
        [VerifiedAtUtc] datetimeoffset(7) NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_Customers] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Customers_KycStatus] CHECK ([KycStatus] BETWEEN 1 AND 2)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065804_InitialCreate'
)
BEGIN
    CREATE TABLE [customer].[OutboxMessages] (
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
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065804_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Customers_CreatedAtUtc] ON [customer].[Customers] ([CreatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065804_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Customers_NationalIdHash] ON [customer].[Customers] ([NationalIdHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065804_InitialCreate'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_OutboxMessages_Unprocessed] ON [customer].[OutboxMessages] ([OccurredOnUtc]) WHERE [ProcessedOnUtc] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221065804_InitialCreate'
)
BEGIN
    INSERT INTO [customer].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261221065804_InitialCreate', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    ALTER TABLE [customer].[Customers] DROP CONSTRAINT [CK_Customers_KycStatus];
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE SEQUENCE [customer].[CustomerNumberSequence] AS int START WITH 1 INCREMENT BY 1 MAXVALUE 99999999 NO CYCLE;
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    ALTER TABLE [customer].[Customers] ADD [CustomerNumber] char(9) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    ALTER TABLE [customer].[Customers] ADD [HomeBranchCode] varchar(10) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    ALTER TABLE [customer].[Customers] ADD [KycExpiresOn] date NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    ALTER TABLE [customer].[Customers] ADD [Status] tinyint NOT NULL DEFAULT CAST(1 AS tinyint);
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    EXEC(N'UPDATE [customer].[Customers]
           SET [CustomerNumber] = ''C'' + RIGHT(''0000000'' + CAST(NEXT VALUE FOR [customer].[CustomerNumberSequence] AS varchar(8)), 8),
               [Status] = CASE [KycStatus] WHEN 2 THEN 2 ELSE 1 END;');
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[customer].[Customers]') AND [c].[name] = N'CustomerNumber');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [customer].[Customers] DROP CONSTRAINT ' + @var + ';');
    EXEC(N'UPDATE [customer].[Customers] SET [CustomerNumber] = ''C'' + RIGHT(''0000000'' + CAST(NEXT VALUE FOR [customer].[CustomerNumberSequence] AS varchar(8)), 8) WHERE [CustomerNumber] IS NULL');
    ALTER TABLE [customer].[Customers] ALTER COLUMN [CustomerNumber] char(9) NOT NULL;
    ALTER TABLE [customer].[Customers] ADD DEFAULT ('C' + RIGHT('0000000' + CAST(NEXT VALUE FOR [customer].[CustomerNumberSequence] AS varchar(8)), 8)) FOR [CustomerNumber];
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE TABLE [customer].[CustomerAddresses] (
        [Id] uniqueidentifier NOT NULL,
        [CustomerId] uniqueidentifier NOT NULL,
        [AddressLine] nvarchar(200) NOT NULL,
        [City] nvarchar(100) NOT NULL,
        [PostalCode] nvarchar(20) NOT NULL,
        [Country] nvarchar(100) NOT NULL,
        [ValidFromUtc] datetimeoffset(7) NOT NULL,
        [ValidToUtc] datetimeoffset(7) NULL,
        CONSTRAINT [PK_CustomerAddresses] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CustomerAddresses_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [customer].[Customers] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE TABLE [customer].[CustomerApplications] (
        [Id] uniqueidentifier NOT NULL,
        [CustomerId] uniqueidentifier NOT NULL,
        [BranchCode] varchar(10) NOT NULL,
        [Channel] tinyint NOT NULL,
        [Status] tinyint NOT NULL,
        [SubmittedBy] nvarchar(200) NOT NULL,
        [SubmittedAtUtc] datetimeoffset(7) NOT NULL,
        [ReviewedBy] nvarchar(200) NULL,
        [DecidedAtUtc] datetimeoffset(7) NULL,
        [Note] nvarchar(500) NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_CustomerApplications] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CustomerApplications_Channel] CHECK ([Channel] BETWEEN 1 AND 2),
        CONSTRAINT [CK_CustomerApplications_DecidedAt] CHECK (([Status] >= 4 AND [DecidedAtUtc] IS NOT NULL) OR ([Status] < 4 AND [DecidedAtUtc] IS NULL)),
        CONSTRAINT [CK_CustomerApplications_Status] CHECK ([Status] BETWEEN 1 AND 6),
        CONSTRAINT [FK_CustomerApplications_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [customer].[Customers] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE TABLE [customer].[CustomerAuditLogs] (
        [Id] uniqueidentifier NOT NULL,
        [Action] tinyint NOT NULL,
        [CustomerId] uniqueidentifier NOT NULL,
        [RelatedId] uniqueidentifier NULL,
        [Details] nvarchar(600) NULL,
        [Actor] nvarchar(200) NOT NULL,
        [CorrelationId] nvarchar(64) NULL,
        [OccurredAtUtc] datetimeoffset(7) NOT NULL,
        CONSTRAINT [PK_CustomerAuditLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CustomerAuditLogs_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [customer].[Customers] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE TABLE [customer].[CustomerDocuments] (
        [Id] uniqueidentifier NOT NULL,
        [CustomerId] uniqueidentifier NOT NULL,
        [Category] tinyint NOT NULL,
        [Type] tinyint NOT NULL,
        [NumberLast4] varchar(4) NULL,
        [ExpiresOn] date NULL,
        [FileName] nvarchar(120) NOT NULL,
        [ContentType] varchar(50) NOT NULL,
        [SizeBytes] int NOT NULL,
        [Sha256] char(64) NOT NULL,
        [Status] tinyint NOT NULL,
        [UploadedBy] nvarchar(200) NOT NULL,
        [UploadedAtUtc] datetimeoffset(7) NOT NULL,
        [ReviewedBy] nvarchar(200) NULL,
        [ReviewedAtUtc] datetimeoffset(7) NULL,
        [RejectionReason] nvarchar(500) NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_CustomerDocuments] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CustomerDocuments_Category] CHECK ([Category] BETWEEN 1 AND 2),
        CONSTRAINT [CK_CustomerDocuments_IdentityExpires] CHECK ([Category] <> 1 OR [ExpiresOn] IS NOT NULL),
        CONSTRAINT [CK_CustomerDocuments_Rejected] CHECK ([Status] <> 3 OR [RejectionReason] IS NOT NULL),
        CONSTRAINT [CK_CustomerDocuments_Reviewed] CHECK ([Status] = 1 OR ([ReviewedBy] IS NOT NULL AND [ReviewedAtUtc] IS NOT NULL)),
        CONSTRAINT [CK_CustomerDocuments_Status] CHECK ([Status] BETWEEN 1 AND 3),
        CONSTRAINT [FK_CustomerDocuments_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [customer].[Customers] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE TABLE [customer].[CustomerKycRecords] (
        [Id] uniqueidentifier NOT NULL,
        [CustomerId] uniqueidentifier NOT NULL,
        [Status] tinyint NOT NULL,
        [Basis] tinyint NOT NULL,
        [DocumentId] uniqueidentifier NULL,
        [Reason] nvarchar(500) NULL,
        [ExpiresOn] date NULL,
        [DecidedBy] nvarchar(200) NOT NULL,
        [DecidedAtUtc] datetimeoffset(7) NOT NULL,
        CONSTRAINT [PK_CustomerKycRecords] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CustomerKycRecords_Basis] CHECK ([Basis] BETWEEN 1 AND 4),
        CONSTRAINT [CK_CustomerKycRecords_Status] CHECK ([Status] BETWEEN 1 AND 3),
        CONSTRAINT [FK_CustomerKycRecords_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [customer].[Customers] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    EXEC(N'INSERT INTO [customer].[CustomerKycRecords] ([Id], [CustomerId], [Status], [Basis], [DecidedBy], [DecidedAtUtc])
           SELECT NEWID(), [Id], 2, 4, N''system'', COALESCE([VerifiedAtUtc], [UpdatedAtUtc]) FROM [customer].[Customers] WHERE [KycStatus] = 2;');
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE TABLE [customer].[CustomerRelationships] (
        [Id] uniqueidentifier NOT NULL,
        [CustomerId] uniqueidentifier NOT NULL,
        [AccountId] uniqueidentifier NOT NULL,
        [StartedBy] nvarchar(200) NOT NULL,
        [StartedAtUtc] datetimeoffset(7) NOT NULL,
        [EndedBy] nvarchar(200) NULL,
        [EndedAtUtc] datetimeoffset(7) NULL,
        [EndReason] nvarchar(500) NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_CustomerRelationships] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_CustomerRelationships_Ended] CHECK (([EndedAtUtc] IS NULL AND [EndedBy] IS NULL AND [EndReason] IS NULL) OR ([EndedAtUtc] IS NOT NULL AND [EndedBy] IS NOT NULL AND [EndReason] IS NOT NULL)),
        CONSTRAINT [FK_CustomerRelationships_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [customer].[Customers] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE TABLE [customer].[CustomerApplicationHistory] (
        [Id] uniqueidentifier NOT NULL,
        [ApplicationId] uniqueidentifier NOT NULL,
        [FromStatus] tinyint NULL,
        [ToStatus] tinyint NOT NULL,
        [Note] nvarchar(500) NULL,
        [Actor] nvarchar(200) NOT NULL,
        [OccurredAtUtc] datetimeoffset(7) NOT NULL,
        CONSTRAINT [PK_CustomerApplicationHistory] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CustomerApplicationHistory_CustomerApplications_ApplicationId] FOREIGN KEY ([ApplicationId]) REFERENCES [customer].[CustomerApplications] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE TABLE [customer].[CustomerDocumentContents] (
        [DocumentId] uniqueidentifier NOT NULL,
        [Nonce] binary(12) NOT NULL,
        [Tag] binary(16) NOT NULL,
        [Ciphertext] varbinary(max) NOT NULL,
        CONSTRAINT [PK_CustomerDocumentContents] PRIMARY KEY ([DocumentId]),
        CONSTRAINT [FK_CustomerDocumentContents_CustomerDocuments_DocumentId] FOREIGN KEY ([DocumentId]) REFERENCES [customer].[CustomerDocuments] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Customers_CustomerNumber] ON [customer].[Customers] ([CustomerNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE INDEX [IX_Customers_Email] ON [customer].[Customers] ([Email]);
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_Customers_KycExpiresOn] ON [customer].[Customers] ([KycExpiresOn]) WHERE [KycExpiresOn] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE INDEX [IX_Customers_LastName_FirstName] ON [customer].[Customers] ([LastName], [FirstName]);
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    EXEC(N'ALTER TABLE [customer].[Customers] ADD CONSTRAINT [CK_Customers_KycExpiresOn] CHECK ([KycExpiresOn] IS NULL OR [KycStatus] = 2)');
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    EXEC(N'ALTER TABLE [customer].[Customers] ADD CONSTRAINT [CK_Customers_KycStatus] CHECK ([KycStatus] BETWEEN 1 AND 3)');
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    EXEC(N'ALTER TABLE [customer].[Customers] ADD CONSTRAINT [CK_Customers_Status] CHECK ([Status] BETWEEN 1 AND 4)');
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_CustomerAddresses_Current] ON [customer].[CustomerAddresses] ([CustomerId]) WHERE [ValidToUtc] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE INDEX [IX_CustomerApplicationHistory_ApplicationId] ON [customer].[CustomerApplicationHistory] ([ApplicationId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE INDEX [IX_CustomerApplications_BranchCode_Status_SubmittedAtUtc] ON [customer].[CustomerApplications] ([BranchCode], [Status], [SubmittedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE INDEX [IX_CustomerApplications_CustomerId] ON [customer].[CustomerApplications] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_CustomerApplications_OneOpen] ON [customer].[CustomerApplications] ([CustomerId]) WHERE [Status] <= 3');
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE INDEX [IX_CustomerAuditLogs_CustomerId_OccurredAtUtc] ON [customer].[CustomerAuditLogs] ([CustomerId], [OccurredAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE INDEX [IX_CustomerDocuments_CustomerId] ON [customer].[CustomerDocuments] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE INDEX [IX_CustomerKycRecords_CustomerId_DecidedAtUtc] ON [customer].[CustomerKycRecords] ([CustomerId], [DecidedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE INDEX [IX_CustomerRelationships_AccountId] ON [customer].[CustomerRelationships] ([AccountId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_CustomerRelationships_AccountId_CustomerId] ON [customer].[CustomerRelationships] ([AccountId], [CustomerId]) WHERE [EndedAtUtc] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    CREATE INDEX [IX_CustomerRelationships_CustomerId] ON [customer].[CustomerRelationships] ([CustomerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230084133_CustomerOnboarding'
)
BEGIN
    INSERT INTO [customer].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261230084133_CustomerOnboarding', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230105409_CustomerNotifications'
)
BEGIN
    CREATE TABLE [customer].[CustomerNotifications] (
        [Id] uniqueidentifier NOT NULL,
        [SourceId] uniqueidentifier NOT NULL,
        [CustomerId] uniqueidentifier NOT NULL,
        [Kind] tinyint NOT NULL,
        [RelatedId] uniqueidentifier NOT NULL,
        [Detail] nvarchar(100) NULL,
        [CreatedAtUtc] datetimeoffset(7) NOT NULL,
        [ReadAtUtc] datetimeoffset(7) NULL,
        CONSTRAINT [PK_CustomerNotifications] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CustomerNotifications_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [customer].[Customers] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230105409_CustomerNotifications'
)
BEGIN
    CREATE INDEX [IX_CustomerNotifications_CustomerId_CreatedAtUtc] ON [customer].[CustomerNotifications] ([CustomerId], [CreatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230105409_CustomerNotifications'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CustomerNotifications_SourceId] ON [customer].[CustomerNotifications] ([SourceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [customer].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261230105409_CustomerNotifications'
)
BEGIN
    INSERT INTO [customer].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261230105409_CustomerNotifications', N'10.0.16');
END;

COMMIT;
GO

