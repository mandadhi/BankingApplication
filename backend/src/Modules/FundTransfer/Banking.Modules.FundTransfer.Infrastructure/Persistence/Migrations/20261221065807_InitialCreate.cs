using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Banking.Modules.FundTransfer.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "transfer");

            migrationBuilder.CreateTable(
                name: "LedgerAccounts",
                schema: "transfer",
                columns: table => new
                {
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Currency = table.Column<string>(type: "char(3)", unicode: false, fixedLength: true, maxLength: 3, nullable: false),
                    BranchCode = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Balance = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    OpenedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false),
                    LastPostedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LedgerAccounts", x => x.AccountId);
                    table.CheckConstraint("CK_LedgerAccounts_Balance", "[Balance] >= 0");
                });

            migrationBuilder.CreateTable(
                name: "OutboxMessages",
                schema: "transfer",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OccurredOnUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ProcessedOnUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: true),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    LastError = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessages", x => x.Id);
                    table.CheckConstraint("CK_OutboxMessages_AttemptCount", "[AttemptCount] >= 0");
                });

            migrationBuilder.CreateTable(
                name: "Transfers",
                schema: "transfer",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reference = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Type = table.Column<byte>(type: "tinyint", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    SourceAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceCustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceAccountMasked = table.Column<string>(type: "varchar(40)", unicode: false, maxLength: 40, nullable: false),
                    BranchCode = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    DestinationAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DestinationCustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DestinationBranchCode = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: true),
                    DestinationAccountMasked = table.Column<string>(type: "varchar(40)", unicode: false, maxLength: 40, nullable: false),
                    BeneficiaryName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    BeneficiaryAccountNumber = table.Column<string>(type: "varchar(34)", unicode: false, maxLength: 34, nullable: true),
                    BankCode = table.Column<string>(type: "varchar(11)", unicode: false, maxLength: 11, nullable: true),
                    BankName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Currency = table.Column<string>(type: "char(3)", unicode: false, fixedLength: true, maxLength: 3, nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: true),
                    InitiatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    InitiatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false),
                    ReviewedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ReviewedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: true),
                    ProcessingStartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: true),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: true),
                    FailureReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Transfers", x => x.Id);
                    table.CheckConstraint("CK_Transfers_Amount", "[Amount] > 0");
                    table.CheckConstraint("CK_Transfers_Destination", "([Type] = 1 AND [DestinationAccountId] IS NOT NULL) OR ([Type] = 2 AND [BeneficiaryAccountNumber] IS NOT NULL AND [BankCode] IS NOT NULL)");
                    table.CheckConstraint("CK_Transfers_Status", "[Status] BETWEEN 1 AND 6");
                    table.CheckConstraint("CK_Transfers_Type", "[Type] BETWEEN 1 AND 2");
                });

            migrationBuilder.CreateTable(
                name: "LedgerEntries",
                schema: "transfer",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<byte>(type: "tinyint", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Currency = table.Column<string>(type: "char(3)", unicode: false, fixedLength: true, maxLength: 3, nullable: false),
                    BalanceAfter = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    BranchCode = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TransferId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PostedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PostedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LedgerEntries", x => x.Id);
                    table.CheckConstraint("CK_LedgerEntries_Amount", "[Amount] <> 0");
                    table.CheckConstraint("CK_LedgerEntries_Kind", "[Kind] BETWEEN 1 AND 7");
                    table.ForeignKey(
                        name: "FK_LedgerEntries_LedgerAccounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "transfer",
                        principalTable: "LedgerAccounts",
                        principalColumn: "AccountId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_AccountId_PostedAtUtc",
                schema: "transfer",
                table: "LedgerEntries",
                columns: new[] { "AccountId", "PostedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_PostedAtUtc_Kind",
                schema: "transfer",
                table: "LedgerEntries",
                columns: new[] { "PostedAtUtc", "Kind" });

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_TransferId",
                schema: "transfer",
                table: "LedgerEntries",
                column: "TransferId",
                filter: "[TransferId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_Unprocessed",
                schema: "transfer",
                table: "OutboxMessages",
                column: "OccurredOnUtc",
                filter: "[ProcessedOnUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Transfers_BranchCode_Status",
                schema: "transfer",
                table: "Transfers",
                columns: new[] { "BranchCode", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Transfers_DestinationCustomerId_InitiatedAtUtc",
                schema: "transfer",
                table: "Transfers",
                columns: new[] { "DestinationCustomerId", "InitiatedAtUtc" },
                filter: "[DestinationCustomerId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Transfers_Reference",
                schema: "transfer",
                table: "Transfers",
                column: "Reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Transfers_SourceAccountId_InitiatedAtUtc",
                schema: "transfer",
                table: "Transfers",
                columns: new[] { "SourceAccountId", "InitiatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Transfers_SourceCustomerId_InitiatedAtUtc",
                schema: "transfer",
                table: "Transfers",
                columns: new[] { "SourceCustomerId", "InitiatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Transfers_Status_ProcessingStartedAtUtc",
                schema: "transfer",
                table: "Transfers",
                columns: new[] { "Status", "ProcessingStartedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LedgerEntries",
                schema: "transfer");

            migrationBuilder.DropTable(
                name: "OutboxMessages",
                schema: "transfer");

            migrationBuilder.DropTable(
                name: "Transfers",
                schema: "transfer");

            migrationBuilder.DropTable(
                name: "LedgerAccounts",
                schema: "transfer");
        }
    }
}
