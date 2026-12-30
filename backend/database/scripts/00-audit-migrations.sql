IF OBJECT_ID(N'[audit].[__EFMigrationsHistory]') IS NULL
BEGIN
    IF SCHEMA_ID(N'audit') IS NULL EXEC(N'CREATE SCHEMA [audit];');
    CREATE TABLE [audit].[__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [audit].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102926_InitialCreate'
)
BEGIN
    IF SCHEMA_ID(N'audit') IS NULL EXEC(N'CREATE SCHEMA [audit];');
END;

IF NOT EXISTS (
    SELECT * FROM [audit].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102926_InitialCreate'
)
BEGIN
    CREATE TABLE [audit].[AuditEntries] (
        [Id] bigint NOT NULL IDENTITY,
        [Action] nvarchar(200) NOT NULL,
        [Module] nvarchar(100) NOT NULL,
        [Outcome] tinyint NOT NULL,
        [ActorSubjectId] nvarchar(200) NULL,
        [ResourceId] nvarchar(100) NULL,
        [CorrelationId] nvarchar(64) NULL,
        [OccurredOnUtc] datetimeoffset(7) NOT NULL,
        [FailureReason] nvarchar(200) NULL,
        CONSTRAINT [PK_AuditEntries] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_AuditEntries_Outcome] CHECK ([Outcome] IN (1, 2, 3))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [audit].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102926_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AuditEntries_ActorSubjectId_OccurredOnUtc] ON [audit].[AuditEntries] ([ActorSubjectId], [OccurredOnUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [audit].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102926_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AuditEntries_Module_ResourceId] ON [audit].[AuditEntries] ([Module], [ResourceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [audit].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102926_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AuditEntries_OccurredOnUtc] ON [audit].[AuditEntries] ([OccurredOnUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [audit].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102926_InitialCreate'
)
BEGIN
    INSERT INTO [audit].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215102926_InitialCreate', N'10.0.16');
END;

COMMIT;
GO

