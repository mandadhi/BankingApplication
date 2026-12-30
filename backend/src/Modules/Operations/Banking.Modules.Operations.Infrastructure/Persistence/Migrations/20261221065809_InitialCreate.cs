using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Banking.Modules.Operations.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "operations");

            migrationBuilder.CreateTable(
                name: "Branches",
                schema: "operations",
                columns: table => new
                {
                    Code = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    City = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Branches", x => x.Code);
                });

            migrationBuilder.CreateTable(
                name: "OutboxMessages",
                schema: "operations",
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
                name: "BranchTargets",
                schema: "operations",
                columns: table => new
                {
                    BranchCode = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Month = table.Column<string>(type: "char(7)", unicode: false, fixedLength: true, maxLength: 7, nullable: false),
                    NewAccountsTarget = table.Column<int>(type: "int", nullable: false),
                    TransactionsTarget = table.Column<int>(type: "int", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BranchTargets", x => new { x.BranchCode, x.Month });
                    table.CheckConstraint("CK_BranchTargets_NewAccounts", "[NewAccountsTarget] >= 0");
                    table.CheckConstraint("CK_BranchTargets_Transactions", "[TransactionsTarget] >= 0");
                    table.ForeignKey(
                        name: "FK_BranchTargets_Branches_BranchCode",
                        column: x => x.BranchCode,
                        principalSchema: "operations",
                        principalTable: "Branches",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Employees",
                schema: "operations",
                columns: table => new
                {
                    SubjectId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    FullName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: false),
                    Role = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    JobTitle = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    BranchCode = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: true),
                    ManagerSubjectId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    LastActivityAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Employees", x => x.SubjectId);
                    table.ForeignKey(
                        name: "FK_Employees_Branches_BranchCode",
                        column: x => x.BranchCode,
                        principalSchema: "operations",
                        principalTable: "Branches",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Tasks",
                schema: "operations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<byte>(type: "tinyint", nullable: false),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    BranchCode = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Priority = table.Column<byte>(type: "tinyint", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    RelatedResourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AssigneeSubjectId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false),
                    AssignedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: true),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: true),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: true),
                    CompletedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CompletionNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DueAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tasks", x => x.Id);
                    table.CheckConstraint("CK_Tasks_Assignee", "[Status] IN (1, 5) OR [AssigneeSubjectId] IS NOT NULL");
                    table.CheckConstraint("CK_Tasks_Priority", "[Priority] BETWEEN 1 AND 3");
                    table.CheckConstraint("CK_Tasks_Status", "[Status] BETWEEN 1 AND 5");
                    table.CheckConstraint("CK_Tasks_Type", "[Type] BETWEEN 1 AND 3");
                    table.ForeignKey(
                        name: "FK_Tasks_Branches_BranchCode",
                        column: x => x.BranchCode,
                        principalSchema: "operations",
                        principalTable: "Branches",
                        principalColumn: "Code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "operations",
                table: "Branches",
                columns: new[] { "Code", "City", "Name" },
                values: new object[,]
                {
                    { "BR001", "Springfield", "Main Street Branch" },
                    { "BR002", "Riverton", "Riverside Branch" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Employees_BranchCode_IsActive",
                schema: "operations",
                table: "Employees",
                columns: new[] { "BranchCode", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_Unprocessed",
                schema: "operations",
                table: "OutboxMessages",
                column: "OccurredOnUtc",
                filter: "[ProcessedOnUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_AssigneeSubjectId_Status",
                schema: "operations",
                table: "Tasks",
                columns: new[] { "AssigneeSubjectId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_BranchCode_Status",
                schema: "operations",
                table: "Tasks",
                columns: new[] { "BranchCode", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_CompletedAtUtc_CompletedBy",
                schema: "operations",
                table: "Tasks",
                columns: new[] { "CompletedAtUtc", "CompletedBy" });

            migrationBuilder.CreateIndex(
                name: "IX_Tasks_Type_RelatedResourceId",
                schema: "operations",
                table: "Tasks",
                columns: new[] { "Type", "RelatedResourceId" },
                unique: true,
                filter: "[RelatedResourceId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BranchTargets",
                schema: "operations");

            migrationBuilder.DropTable(
                name: "Employees",
                schema: "operations");

            migrationBuilder.DropTable(
                name: "OutboxMessages",
                schema: "operations");

            migrationBuilder.DropTable(
                name: "Tasks",
                schema: "operations");

            migrationBuilder.DropTable(
                name: "Branches",
                schema: "operations");
        }
    }
}
