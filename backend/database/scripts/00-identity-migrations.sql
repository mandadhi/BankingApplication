IF OBJECT_ID(N'[identity].[__EFMigrationsHistory]') IS NULL
BEGIN
    IF SCHEMA_ID(N'identity') IS NULL EXEC(N'CREATE SCHEMA [identity];');
    CREATE TABLE [identity].[__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102922_InitialCreate'
)
BEGIN
    IF SCHEMA_ID(N'identity') IS NULL EXEC(N'CREATE SCHEMA [identity];');
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102922_InitialCreate'
)
BEGIN
    CREATE TABLE [identity].[UserAccessProfiles] (
        [Id] uniqueidentifier NOT NULL,
        [SubjectId] nvarchar(200) NOT NULL,
        [CustomerId] uniqueidentifier NULL,
        [IsActive] bit NOT NULL,
        [CreatedAtUtc] datetimeoffset(7) NOT NULL,
        [UpdatedAtUtc] datetimeoffset(7) NULL,
        [RowVersion] rowversion NULL,
        CONSTRAINT [PK_UserAccessProfiles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102922_InitialCreate'
)
BEGIN
    CREATE TABLE [identity].[UserBranchAssignments] (
        [ProfileId] uniqueidentifier NOT NULL,
        [BranchCode] varchar(10) NOT NULL,
        CONSTRAINT [PK_UserBranchAssignments] PRIMARY KEY ([ProfileId], [BranchCode]),
        CONSTRAINT [CK_UserBranchAssignments_BranchCode] CHECK (LEN([BranchCode]) BETWEEN 3 AND 10),
        CONSTRAINT [FK_UserBranchAssignments_UserAccessProfiles_ProfileId] FOREIGN KEY ([ProfileId]) REFERENCES [identity].[UserAccessProfiles] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102922_InitialCreate'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_UserAccessProfiles_CustomerId] ON [identity].[UserAccessProfiles] ([CustomerId]) WHERE [CustomerId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102922_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_UserAccessProfiles_SubjectId] ON [identity].[UserAccessProfiles] ([SubjectId]);
END;

IF NOT EXISTS (
    SELECT * FROM [identity].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261215102922_InitialCreate'
)
BEGIN
    INSERT INTO [identity].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261215102922_InitialCreate', N'10.0.16');
END;

COMMIT;
GO

