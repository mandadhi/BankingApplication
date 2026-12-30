using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Banking.Modules.TransactionManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "transactions");

            migrationBuilder.CreateTable(
                name: "LedgerAccounts",
                schema: "transactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Kind = table.Column<byte>(type: "tinyint", nullable: false),
                    Code = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: true),
                    Currency = table.Column<string>(type: "char(3)", unicode: false, fixedLength: true, maxLength: 3, nullable: false),
                    BranchCode = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: true),
                    Balance = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    OpenedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false),
                    LastPostedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LedgerAccounts", x => x.Id);
                    table.CheckConstraint("CK_LedgerAccounts_Balance", "([Kind] = 1 AND [Balance] IS NOT NULL AND [Balance] >= 0) OR ([Kind] = 2 AND [Balance] IS NULL)");
                    table.CheckConstraint("CK_LedgerAccounts_Code", "([Kind] = 1 AND [Code] IS NULL AND [BranchCode] IS NOT NULL) OR ([Kind] = 2 AND [Code] IS NOT NULL)");
                });

            migrationBuilder.CreateTable(
                name: "OutboxMessages",
                schema: "transactions",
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
                name: "TransactionLimits",
                schema: "transactions",
                columns: table => new
                {
                    Type = table.Column<byte>(type: "tinyint", nullable: false),
                    Currency = table.Column<string>(type: "char(3)", unicode: false, fixedLength: true, maxLength: 3, nullable: false),
                    PerTransaction = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Daily = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TransactionLimits", x => new { x.Type, x.Currency });
                    table.CheckConstraint("CK_TransactionLimits_Amounts", "[PerTransaction] > 0 AND [Daily] >= [PerTransaction]");
                    table.CheckConstraint("CK_TransactionLimits_Type", "[Type] BETWEEN 1 AND 3");
                });

            migrationBuilder.CreateTable(
                name: "Transactions",
                schema: "transactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reference = table.Column<string>(type: "varchar(24)", unicode: false, maxLength: 24, nullable: false),
                    Type = table.Column<byte>(type: "tinyint", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    Channel = table.Column<byte>(type: "tinyint", nullable: false),
                    SourceAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceCustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SourceAccountMasked = table.Column<string>(type: "varchar(40)", unicode: false, maxLength: 40, nullable: true),
                    SourceBranchCode = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: true),
                    DestinationAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DestinationCustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DestinationAccountMasked = table.Column<string>(type: "varchar(40)", unicode: false, maxLength: 40, nullable: true),
                    DestinationBranchCode = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Currency = table.Column<string>(type: "char(3)", unicode: false, fixedLength: true, maxLength: 3, nullable: false),
                    DestinationAmount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    DestinationCurrency = table.Column<string>(type: "char(3)", unicode: false, fixedLength: true, maxLength: 3, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(140)", maxLength: 140, nullable: true),
                    InitiatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    InitiatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: true),
                    FailureCode = table.Column<string>(type: "varchar(60)", unicode: false, maxLength: 60, nullable: true),
                    FailureReason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    IdempotencyKey = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: true, collation: "Latin1_General_100_BIN2"),
                    RequestHash = table.Column<string>(type: "char(64)", unicode: false, fixedLength: true, maxLength: 64, nullable: true),
                    ExternalId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Transactions", x => x.Id);
                    table.CheckConstraint("CK_Transactions_Accounts", "([SourceAccountId] IS NOT NULL OR [DestinationAccountId] IS NOT NULL) AND ([SourceAccountId] IS NULL OR [DestinationAccountId] IS NULL OR [SourceAccountId] <> [DestinationAccountId])");
                    table.CheckConstraint("CK_Transactions_Amount", "[Amount] > 0 AND [DestinationAmount] > 0");
                    table.CheckConstraint("CK_Transactions_Channel", "[Channel] BETWEEN 1 AND 4");
                    table.CheckConstraint("CK_Transactions_Failure", "([Status] = 4 AND [FailureCode] IS NOT NULL) OR ([Status] <> 4 AND [FailureCode] IS NULL)");
                    table.CheckConstraint("CK_Transactions_Status", "[Status] BETWEEN 1 AND 5");
                    table.CheckConstraint("CK_Transactions_Type", "[Type] BETWEEN 1 AND 7");
                });

            migrationBuilder.CreateTable(
                name: "LedgerEntries",
                schema: "transactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TransactionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineNumber = table.Column<int>(type: "int", nullable: false),
                    LedgerAccountId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Direction = table.Column<byte>(type: "tinyint", nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: false),
                    Currency = table.Column<string>(type: "char(3)", unicode: false, fixedLength: true, maxLength: 3, nullable: false),
                    BalanceAfter = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PostedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    PostedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LedgerEntries", x => x.Id);
                    table.CheckConstraint("CK_LedgerEntries_Amount", "[Amount] > 0");
                    table.CheckConstraint("CK_LedgerEntries_Direction", "[Direction] BETWEEN 1 AND 2");
                    table.ForeignKey(
                        name: "FK_LedgerEntries_LedgerAccounts_LedgerAccountId",
                        column: x => x.LedgerAccountId,
                        principalSchema: "transactions",
                        principalTable: "LedgerAccounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LedgerEntries_Transactions_TransactionId",
                        column: x => x.TransactionId,
                        principalSchema: "transactions",
                        principalTable: "Transactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TransactionAuditLogs",
                schema: "transactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<byte>(type: "tinyint", nullable: false),
                    TransactionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Reference = table.Column<string>(type: "varchar(24)", unicode: false, maxLength: 24, nullable: true),
                    Actor = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Details = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CorrelationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TransactionAuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TransactionAuditLogs_Transactions_TransactionId",
                        column: x => x.TransactionId,
                        principalSchema: "transactions",
                        principalTable: "Transactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TransactionReversals",
                schema: "transactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OriginalTransactionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OriginalReference = table.Column<string>(type: "varchar(24)", unicode: false, maxLength: 24, nullable: false),
                    ReversalTransactionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReversalReference = table.Column<string>(type: "varchar(24)", unicode: false, maxLength: 24, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ReversedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ReversedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TransactionReversals", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TransactionReversals_Transactions_OriginalTransactionId",
                        column: x => x.OriginalTransactionId,
                        principalSchema: "transactions",
                        principalTable: "Transactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TransactionReversals_Transactions_ReversalTransactionId",
                        column: x => x.ReversalTransactionId,
                        principalSchema: "transactions",
                        principalTable: "Transactions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "transactions",
                table: "LedgerAccounts",
                columns: new[] { "Id", "Balance", "BranchCode", "Code", "Currency", "Kind", "LastPostedAtUtc", "OpenedAtUtc" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0001-000000000001"), null, null, "CASH-USD", "USD", (byte)2, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("00000000-0000-0000-0001-000000000002"), null, null, "CASH-EUR", "EUR", (byte)2, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("00000000-0000-0000-0001-000000000003"), null, null, "CASH-GBP", "GBP", (byte)2, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("00000000-0000-0000-0001-000000000004"), null, null, "CASH-INR", "INR", (byte)2, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("00000000-0000-0000-0002-000000000001"), null, null, "CLEARING-USD", "USD", (byte)2, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("00000000-0000-0000-0002-000000000002"), null, null, "CLEARING-EUR", "EUR", (byte)2, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("00000000-0000-0000-0002-000000000003"), null, null, "CLEARING-GBP", "GBP", (byte)2, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("00000000-0000-0000-0002-000000000004"), null, null, "CLEARING-INR", "INR", (byte)2, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("00000000-0000-0000-0003-000000000001"), null, null, "FX-USD", "USD", (byte)2, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("00000000-0000-0000-0003-000000000002"), null, null, "FX-EUR", "EUR", (byte)2, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("00000000-0000-0000-0003-000000000003"), null, null, "FX-GBP", "GBP", (byte)2, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("00000000-0000-0000-0003-000000000004"), null, null, "FX-INR", "INR", (byte)2, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("00000000-0000-0000-0004-000000000001"), null, null, "OPENING-USD", "USD", (byte)2, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("00000000-0000-0000-0004-000000000002"), null, null, "OPENING-EUR", "EUR", (byte)2, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("00000000-0000-0000-0004-000000000003"), null, null, "OPENING-GBP", "GBP", (byte)2, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("00000000-0000-0000-0004-000000000004"), null, null, "OPENING-INR", "INR", (byte)2, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
                });

            migrationBuilder.InsertData(
                schema: "transactions",
                table: "TransactionLimits",
                columns: new[] { "Currency", "Type", "Daily", "PerTransaction", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[,]
                {
                    { "EUR", (byte)1, 5000000m, 1000000m, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system" },
                    { "GBP", (byte)1, 5000000m, 1000000m, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system" },
                    { "INR", (byte)1, 5000000m, 1000000m, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system" },
                    { "USD", (byte)1, 5000000m, 1000000m, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system" },
                    { "EUR", (byte)2, 2000000m, 1000000m, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system" },
                    { "GBP", (byte)2, 2000000m, 1000000m, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system" },
                    { "INR", (byte)2, 2000000m, 1000000m, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system" },
                    { "USD", (byte)2, 2000000m, 1000000m, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system" },
                    { "EUR", (byte)3, 50000m, 50000m, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system" },
                    { "GBP", (byte)3, 50000m, 50000m, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system" },
                    { "INR", (byte)3, 50000m, 50000m, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system" },
                    { "USD", (byte)3, 50000m, 50000m, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_LedgerAccounts_Code",
                schema: "transactions",
                table: "LedgerAccounts",
                column: "Code",
                unique: true,
                filter: "[Code] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_LedgerAccountId_PostedAtUtc",
                schema: "transactions",
                table: "LedgerEntries",
                columns: new[] { "LedgerAccountId", "PostedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_TransactionId_LineNumber",
                schema: "transactions",
                table: "LedgerEntries",
                columns: new[] { "TransactionId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_Unprocessed",
                schema: "transactions",
                table: "OutboxMessages",
                column: "OccurredOnUtc",
                filter: "[ProcessedOnUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TransactionAuditLogs_OccurredAtUtc",
                schema: "transactions",
                table: "TransactionAuditLogs",
                column: "OccurredAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_TransactionAuditLogs_TransactionId_OccurredAtUtc",
                schema: "transactions",
                table: "TransactionAuditLogs",
                columns: new[] { "TransactionId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_TransactionReversals_OriginalTransactionId",
                schema: "transactions",
                table: "TransactionReversals",
                column: "OriginalTransactionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TransactionReversals_ReversalTransactionId",
                schema: "transactions",
                table: "TransactionReversals",
                column: "ReversalTransactionId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_DestinationAccountId_InitiatedAtUtc",
                schema: "transactions",
                table: "Transactions",
                columns: new[] { "DestinationAccountId", "InitiatedAtUtc" },
                filter: "[DestinationAccountId] IS NOT NULL")
                .Annotation("SqlServer:Include", new[] { "Type", "Status", "Amount" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_DestinationBranchCode_InitiatedAtUtc",
                schema: "transactions",
                table: "Transactions",
                columns: new[] { "DestinationBranchCode", "InitiatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_DestinationCustomerId_InitiatedAtUtc",
                schema: "transactions",
                table: "Transactions",
                columns: new[] { "DestinationCustomerId", "InitiatedAtUtc" },
                filter: "[DestinationCustomerId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_ExternalId_Type",
                schema: "transactions",
                table: "Transactions",
                columns: new[] { "ExternalId", "Type" },
                unique: true,
                filter: "[ExternalId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_InitiatedAtUtc",
                schema: "transactions",
                table: "Transactions",
                column: "InitiatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_InitiatedBy_IdempotencyKey",
                schema: "transactions",
                table: "Transactions",
                columns: new[] { "InitiatedBy", "IdempotencyKey" },
                unique: true,
                filter: "[IdempotencyKey] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_Reference",
                schema: "transactions",
                table: "Transactions",
                column: "Reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_SourceAccountId_InitiatedAtUtc",
                schema: "transactions",
                table: "Transactions",
                columns: new[] { "SourceAccountId", "InitiatedAtUtc" },
                filter: "[SourceAccountId] IS NOT NULL")
                .Annotation("SqlServer:Include", new[] { "Type", "Status", "Amount" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_SourceBranchCode_InitiatedAtUtc",
                schema: "transactions",
                table: "Transactions",
                columns: new[] { "SourceBranchCode", "InitiatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_SourceCustomerId_InitiatedAtUtc",
                schema: "transactions",
                table: "Transactions",
                columns: new[] { "SourceCustomerId", "InitiatedAtUtc" },
                filter: "[SourceCustomerId] IS NOT NULL");

            // Posted money, reversals and audit rows can be added but never changed, not even by hand.
            foreach (var table in new[] { "LedgerEntries", "TransactionReversals", "TransactionAuditLogs" })
            {
                migrationBuilder.Sql($"""
                    EXEC(N'CREATE TRIGGER [transactions].[TR_{table}_AppendOnly] ON [transactions].[{table}] INSTEAD OF UPDATE, DELETE AS
                    BEGIN
                        SET NOCOUNT ON;
                        THROW 51000, N''Rows in this table are append-only. Post a compensating transaction instead.'', 1;
                    END');
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LedgerEntries",
                schema: "transactions");

            migrationBuilder.DropTable(
                name: "OutboxMessages",
                schema: "transactions");

            migrationBuilder.DropTable(
                name: "TransactionAuditLogs",
                schema: "transactions");

            migrationBuilder.DropTable(
                name: "TransactionLimits",
                schema: "transactions");

            migrationBuilder.DropTable(
                name: "TransactionReversals",
                schema: "transactions");

            migrationBuilder.DropTable(
                name: "LedgerAccounts",
                schema: "transactions");

            migrationBuilder.DropTable(
                name: "Transactions",
                schema: "transactions");
        }
    }
}
