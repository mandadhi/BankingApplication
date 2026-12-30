using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Banking.Modules.AccountManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "account");

            migrationBuilder.CreateSequence(
                name: "AccountNumberSequence",
                schema: "account",
                startValue: 10000000001L,
                maxValue: 99999999999L);

            migrationBuilder.CreateTable(
                name: "AccountTypes",
                schema: "account",
                columns: table => new
                {
                    Code = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Category = table.Column<byte>(type: "tinyint", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountTypes", x => x.Code);
                    table.CheckConstraint("CK_AccountTypes_Category", "[Category] BETWEEN 1 AND 3");
                });

            migrationBuilder.CreateTable(
                name: "OutboxMessages",
                schema: "account",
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
                name: "BankAccounts",
                schema: "account",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountNumber = table.Column<string>(type: "char(12)", unicode: false, fixedLength: true, maxLength: 12, nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountTypeCode = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    Currency = table.Column<string>(type: "char(3)", unicode: false, fixedLength: true, maxLength: 3, nullable: false),
                    BranchCode = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false),
                    ActivatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: true),
                    ClosedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: true),
                    LastModifiedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BankAccounts", x => x.Id);
                    table.CheckConstraint("CK_BankAccounts_ActivatedAt", "[Status] IN (1, 5) OR [ActivatedAtUtc] IS NOT NULL");
                    table.CheckConstraint("CK_BankAccounts_ClosedAt", "([Status] = 4 AND [ClosedAtUtc] IS NOT NULL) OR ([Status] <> 4 AND [ClosedAtUtc] IS NULL)");
                    table.CheckConstraint("CK_BankAccounts_Currency", "LEN([Currency]) = 3");
                    table.CheckConstraint("CK_BankAccounts_Status", "[Status] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_BankAccounts_AccountTypes_AccountTypeCode",
                        column: x => x.AccountTypeCode,
                        principalSchema: "account",
                        principalTable: "AccountTypes",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AccountStatusHistory",
                schema: "account",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromStatus = table.Column<byte>(type: "tinyint", nullable: true),
                    ToStatus = table.Column<byte>(type: "tinyint", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ChangedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ChangedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountStatusHistory", x => x.Id);
                    table.CheckConstraint("CK_AccountStatusHistory_FromStatus", "[FromStatus] IS NULL OR [FromStatus] BETWEEN 1 AND 5");
                    table.CheckConstraint("CK_AccountStatusHistory_ToStatus", "[ToStatus] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_AccountStatusHistory_BankAccounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "account",
                        principalTable: "BankAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "account",
                table: "AccountTypes",
                columns: new[] { "Code", "Category", "IsActive", "Name" },
                values: new object[,]
                {
                    { "CURRENT", (byte)2, true, "Current Account" },
                    { "SALARY", (byte)3, true, "Salary Account" },
                    { "SAVINGS", (byte)1, true, "Savings Account" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccountStatusHistory_AccountId_ChangedAtUtc",
                schema: "account",
                table: "AccountStatusHistory",
                columns: new[] { "AccountId", "ChangedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AccountTypes_Name",
                schema: "account",
                table: "AccountTypes",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankAccounts_AccountNumber",
                schema: "account",
                table: "BankAccounts",
                column: "AccountNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BankAccounts_AccountTypeCode",
                schema: "account",
                table: "BankAccounts",
                column: "AccountTypeCode");

            migrationBuilder.CreateIndex(
                name: "IX_BankAccounts_BranchCode_Status",
                schema: "account",
                table: "BankAccounts",
                columns: new[] { "BranchCode", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_BankAccounts_CustomerId",
                schema: "account",
                table: "BankAccounts",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_Unprocessed",
                schema: "account",
                table: "OutboxMessages",
                column: "OccurredOnUtc",
                filter: "[ProcessedOnUtc] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccountStatusHistory",
                schema: "account");

            migrationBuilder.DropTable(
                name: "OutboxMessages",
                schema: "account");

            migrationBuilder.DropTable(
                name: "BankAccounts",
                schema: "account");

            migrationBuilder.DropTable(
                name: "AccountTypes",
                schema: "account");

            migrationBuilder.DropSequence(
                name: "AccountNumberSequence",
                schema: "account");
        }
    }
}
