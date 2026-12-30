using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Banking.Platform.Audit.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "audit");

            migrationBuilder.CreateTable(
                name: "AuditEntries",
                schema: "audit",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Action = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Module = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Outcome = table.Column<byte>(type: "tinyint", nullable: false),
                    ActorSubjectId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ResourceId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    OccurredOnUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false),
                    FailureReason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditEntries", x => x.Id);
                    table.CheckConstraint("CK_AuditEntries_Outcome", "[Outcome] IN (1, 2, 3)");
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditEntries_ActorSubjectId_OccurredOnUtc",
                schema: "audit",
                table: "AuditEntries",
                columns: new[] { "ActorSubjectId", "OccurredOnUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditEntries_Module_ResourceId",
                schema: "audit",
                table: "AuditEntries",
                columns: new[] { "Module", "ResourceId" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditEntries_OccurredOnUtc",
                schema: "audit",
                table: "AuditEntries",
                column: "OccurredOnUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuditEntries",
                schema: "audit");
        }
    }
}
