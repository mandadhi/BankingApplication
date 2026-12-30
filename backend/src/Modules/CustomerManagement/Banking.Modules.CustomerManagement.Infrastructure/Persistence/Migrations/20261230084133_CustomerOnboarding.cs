using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Banking.Modules.CustomerManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CustomerOnboarding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Customers_KycStatus",
                schema: "customer",
                table: "Customers");

            migrationBuilder.CreateSequence<int>(
                name: "CustomerNumberSequence",
                schema: "customer",
                maxValue: 99999999L);

            migrationBuilder.AddColumn<string>(
                name: "CustomerNumber",
                schema: "customer",
                table: "Customers",
                type: "char(9)",
                unicode: false,
                fixedLength: true,
                maxLength: 9,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HomeBranchCode",
                schema: "customer",
                table: "Customers",
                type: "varchar(10)",
                unicode: false,
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "KycExpiresOn",
                schema: "customer",
                table: "Customers",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "Status",
                schema: "customer",
                table: "Customers",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)1);

            // Existing customers keep everything they have. They get a number, and those the bank has already verified are
            // active. EXEC: the columns do not exist yet when a script containing this batch is compiled.
            migrationBuilder.Sql("""
                EXEC(N'UPDATE [customer].[Customers]
                       SET [CustomerNumber] = ''C'' + RIGHT(''0000000'' + CAST(NEXT VALUE FOR [customer].[CustomerNumberSequence] AS varchar(8)), 8),
                           [Status] = CASE [KycStatus] WHEN 2 THEN 2 ELSE 1 END;');
                """);

            migrationBuilder.AlterColumn<string>(
                name: "CustomerNumber",
                schema: "customer",
                table: "Customers",
                type: "char(9)",
                unicode: false,
                fixedLength: true,
                maxLength: 9,
                nullable: false,
                defaultValueSql: "'C' + RIGHT('0000000' + CAST(NEXT VALUE FOR [customer].[CustomerNumberSequence] AS varchar(8)), 8)",
                oldClrType: typeof(string),
                oldType: "char(9)",
                oldUnicode: false,
                oldFixedLength: true,
                oldMaxLength: 9,
                oldNullable: true);

            migrationBuilder.CreateTable(
                name: "CustomerAddresses",
                schema: "customer",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AddressLine = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PostalCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Country = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ValidFromUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false),
                    ValidToUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerAddresses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomerAddresses_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "customer",
                        principalTable: "Customers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "CustomerApplications",
                schema: "customer",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BranchCode = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Channel = table.Column<byte>(type: "tinyint", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    SubmittedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SubmittedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: true),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerApplications", x => x.Id);
                    table.CheckConstraint("CK_CustomerApplications_Channel", "[Channel] BETWEEN 1 AND 2");
                    table.CheckConstraint("CK_CustomerApplications_DecidedAt", "([Status] >= 4 AND [DecidedAtUtc] IS NOT NULL) OR ([Status] < 4 AND [DecidedAtUtc] IS NULL)");
                    table.CheckConstraint("CK_CustomerApplications_Status", "[Status] BETWEEN 1 AND 6");
                    table.ForeignKey(
                        name: "FK_CustomerApplications_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "customer",
                        principalTable: "Customers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "CustomerAuditLogs",
                schema: "customer",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<byte>(type: "tinyint", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RelatedId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Details = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    Actor = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerAuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomerAuditLogs_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "customer",
                        principalTable: "Customers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "CustomerDocuments",
                schema: "customer",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Category = table.Column<byte>(type: "tinyint", nullable: false),
                    Type = table.Column<byte>(type: "tinyint", nullable: false),
                    NumberLast4 = table.Column<string>(type: "varchar(4)", unicode: false, maxLength: 4, nullable: true),
                    ExpiresOn = table.Column<DateOnly>(type: "date", nullable: true),
                    FileName = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    ContentType = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    SizeBytes = table.Column<int>(type: "int", nullable: false),
                    Sha256 = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    UploadedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    UploadedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: true),
                    RejectionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerDocuments", x => x.Id);
                    table.CheckConstraint("CK_CustomerDocuments_Category", "[Category] BETWEEN 1 AND 2");
                    table.CheckConstraint("CK_CustomerDocuments_IdentityExpires", "[Category] <> 1 OR [ExpiresOn] IS NOT NULL");
                    table.CheckConstraint("CK_CustomerDocuments_Rejected", "[Status] <> 3 OR [RejectionReason] IS NOT NULL");
                    table.CheckConstraint("CK_CustomerDocuments_Reviewed", "[Status] = 1 OR ([ReviewedBy] IS NOT NULL AND [ReviewedAtUtc] IS NOT NULL)");
                    table.CheckConstraint("CK_CustomerDocuments_Status", "[Status] BETWEEN 1 AND 3");
                    table.ForeignKey(
                        name: "FK_CustomerDocuments_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "customer",
                        principalTable: "Customers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "CustomerKycRecords",
                schema: "customer",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    Basis = table.Column<byte>(type: "tinyint", nullable: false),
                    DocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ExpiresOn = table.Column<DateOnly>(type: "date", nullable: true),
                    DecidedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerKycRecords", x => x.Id);
                    table.CheckConstraint("CK_CustomerKycRecords_Basis", "[Basis] BETWEEN 1 AND 4");
                    table.CheckConstraint("CK_CustomerKycRecords_Status", "[Status] BETWEEN 1 AND 3");
                    table.ForeignKey(
                        name: "FK_CustomerKycRecords_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "customer",
                        principalTable: "Customers",
                        principalColumn: "Id");
                });

            // Start the KYC history of already verified customers with the decision that is on record.
            migrationBuilder.Sql("""
                EXEC(N'INSERT INTO [customer].[CustomerKycRecords] ([Id], [CustomerId], [Status], [Basis], [DecidedBy], [DecidedAtUtc])
                       SELECT NEWID(), [Id], 2, 4, N''system'', COALESCE([VerifiedAtUtc], [UpdatedAtUtc]) FROM [customer].[Customers] WHERE [KycStatus] = 2;');
                """);

            migrationBuilder.CreateTable(
                name: "CustomerRelationships",
                schema: "customer",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false),
                    EndedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    EndedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: true),
                    EndReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerRelationships", x => x.Id);
                    table.CheckConstraint("CK_CustomerRelationships_Ended", "([EndedAtUtc] IS NULL AND [EndedBy] IS NULL AND [EndReason] IS NULL) OR ([EndedAtUtc] IS NOT NULL AND [EndedBy] IS NOT NULL AND [EndReason] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_CustomerRelationships_Customers_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "customer",
                        principalTable: "Customers",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "CustomerApplicationHistory",
                schema: "customer",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromStatus = table.Column<byte>(type: "tinyint", nullable: true),
                    ToStatus = table.Column<byte>(type: "tinyint", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Actor = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerApplicationHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomerApplicationHistory_CustomerApplications_ApplicationId",
                        column: x => x.ApplicationId,
                        principalSchema: "customer",
                        principalTable: "CustomerApplications",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "CustomerDocumentContents",
                schema: "customer",
                columns: table => new
                {
                    DocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nonce = table.Column<byte[]>(type: "binary(12)", fixedLength: true, maxLength: 12, nullable: false),
                    Tag = table.Column<byte[]>(type: "binary(16)", fixedLength: true, maxLength: 16, nullable: false),
                    Ciphertext = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerDocumentContents", x => x.DocumentId);
                    table.ForeignKey(
                        name: "FK_CustomerDocumentContents_CustomerDocuments_DocumentId",
                        column: x => x.DocumentId,
                        principalSchema: "customer",
                        principalTable: "CustomerDocuments",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Customers_CustomerNumber",
                schema: "customer",
                table: "Customers",
                column: "CustomerNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Customers_Email",
                schema: "customer",
                table: "Customers",
                column: "Email");

            migrationBuilder.CreateIndex(
                name: "IX_Customers_KycExpiresOn",
                schema: "customer",
                table: "Customers",
                column: "KycExpiresOn",
                filter: "[KycExpiresOn] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Customers_LastName_FirstName",
                schema: "customer",
                table: "Customers",
                columns: new[] { "LastName", "FirstName" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Customers_KycExpiresOn",
                schema: "customer",
                table: "Customers",
                sql: "[KycExpiresOn] IS NULL OR [KycStatus] = 2");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Customers_KycStatus",
                schema: "customer",
                table: "Customers",
                sql: "[KycStatus] BETWEEN 1 AND 3");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Customers_Status",
                schema: "customer",
                table: "Customers",
                sql: "[Status] BETWEEN 1 AND 4");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAddresses_Current",
                schema: "customer",
                table: "CustomerAddresses",
                column: "CustomerId",
                unique: true,
                filter: "[ValidToUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerApplicationHistory_ApplicationId",
                schema: "customer",
                table: "CustomerApplicationHistory",
                column: "ApplicationId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerApplications_BranchCode_Status_SubmittedAtUtc",
                schema: "customer",
                table: "CustomerApplications",
                columns: new[] { "BranchCode", "Status", "SubmittedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerApplications_CustomerId",
                schema: "customer",
                table: "CustomerApplications",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerApplications_OneOpen",
                schema: "customer",
                table: "CustomerApplications",
                column: "CustomerId",
                unique: true,
                filter: "[Status] <= 3");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerAuditLogs_CustomerId_OccurredAtUtc",
                schema: "customer",
                table: "CustomerAuditLogs",
                columns: new[] { "CustomerId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerDocuments_CustomerId",
                schema: "customer",
                table: "CustomerDocuments",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerKycRecords_CustomerId_DecidedAtUtc",
                schema: "customer",
                table: "CustomerKycRecords",
                columns: new[] { "CustomerId", "DecidedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerRelationships_AccountId",
                schema: "customer",
                table: "CustomerRelationships",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerRelationships_AccountId_CustomerId",
                schema: "customer",
                table: "CustomerRelationships",
                columns: new[] { "AccountId", "CustomerId" },
                unique: true,
                filter: "[EndedAtUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerRelationships_CustomerId",
                schema: "customer",
                table: "CustomerRelationships",
                column: "CustomerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomerAddresses",
                schema: "customer");

            migrationBuilder.DropTable(
                name: "CustomerApplicationHistory",
                schema: "customer");

            migrationBuilder.DropTable(
                name: "CustomerAuditLogs",
                schema: "customer");

            migrationBuilder.DropTable(
                name: "CustomerDocumentContents",
                schema: "customer");

            migrationBuilder.DropTable(
                name: "CustomerKycRecords",
                schema: "customer");

            migrationBuilder.DropTable(
                name: "CustomerRelationships",
                schema: "customer");

            migrationBuilder.DropTable(
                name: "CustomerApplications",
                schema: "customer");

            migrationBuilder.DropTable(
                name: "CustomerDocuments",
                schema: "customer");

            migrationBuilder.DropIndex(
                name: "IX_Customers_CustomerNumber",
                schema: "customer",
                table: "Customers");

            migrationBuilder.DropIndex(
                name: "IX_Customers_Email",
                schema: "customer",
                table: "Customers");

            migrationBuilder.DropIndex(
                name: "IX_Customers_KycExpiresOn",
                schema: "customer",
                table: "Customers");

            migrationBuilder.DropIndex(
                name: "IX_Customers_LastName_FirstName",
                schema: "customer",
                table: "Customers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Customers_KycExpiresOn",
                schema: "customer",
                table: "Customers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Customers_KycStatus",
                schema: "customer",
                table: "Customers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Customers_Status",
                schema: "customer",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "CustomerNumber",
                schema: "customer",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "HomeBranchCode",
                schema: "customer",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "KycExpiresOn",
                schema: "customer",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "Status",
                schema: "customer",
                table: "Customers");

            migrationBuilder.DropSequence(
                name: "CustomerNumberSequence",
                schema: "customer");

            // The previous version only knows Pending and Verified.
            migrationBuilder.Sql("UPDATE [customer].[Customers] SET [KycStatus] = 1 WHERE [KycStatus] = 3;");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Customers_KycStatus",
                schema: "customer",
                table: "Customers",
                sql: "[KycStatus] BETWEEN 1 AND 2");
        }
    }
}
