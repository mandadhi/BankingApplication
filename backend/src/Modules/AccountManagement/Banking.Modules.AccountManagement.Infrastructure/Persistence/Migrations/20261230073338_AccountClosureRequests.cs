using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Banking.Modules.AccountManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AccountClosureRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AccountClosureRequests",
                schema: "account",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    RequestedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false),
                    DecidedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DecidedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: true),
                    DecisionReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountClosureRequests", x => x.Id);
                    table.CheckConstraint("CK_AccountClosureRequests_Decision", "([Status] = 1 AND [DecidedAtUtc] IS NULL) OR ([Status] <> 1 AND [DecidedAtUtc] IS NOT NULL AND [DecidedBy] IS NOT NULL)");
                    table.CheckConstraint("CK_AccountClosureRequests_Status", "[Status] BETWEEN 1 AND 4");
                    table.ForeignKey(
                        name: "FK_AccountClosureRequests_BankAccounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "account",
                        principalTable: "BankAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccountClosureRequests_AccountId_RequestedAtUtc",
                schema: "account",
                table: "AccountClosureRequests",
                columns: new[] { "AccountId", "RequestedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "UX_AccountClosureRequests_Pending",
                schema: "account",
                table: "AccountClosureRequests",
                column: "AccountId",
                unique: true,
                filter: "[Status] = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccountClosureRequests",
                schema: "account");
        }
    }
}
