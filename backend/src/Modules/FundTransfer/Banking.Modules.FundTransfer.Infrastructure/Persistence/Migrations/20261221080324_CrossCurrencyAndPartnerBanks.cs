using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Banking.Modules.FundTransfer.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CrossCurrencyAndPartnerBanks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "DestinationAmount",
                schema: "transfer",
                table: "Transfers",
                type: "decimal(19,4)",
                precision: 19,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "DestinationCurrency",
                schema: "transfer",
                table: "Transfers",
                type: "char(3)",
                unicode: false,
                fixedLength: true,
                maxLength: 3,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRate",
                schema: "transfer",
                table: "Transfers",
                type: "decimal(18,8)",
                precision: 18,
                scale: 8,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "ExchangeRates",
                schema: "transfer",
                columns: table => new
                {
                    Currency = table.Column<string>(type: "char(3)", unicode: false, fixedLength: true, maxLength: 3, nullable: false),
                    UnitsPerBase = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", precision: 7, nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExchangeRates", x => x.Currency);
                    table.CheckConstraint("CK_ExchangeRates_Units", "[UnitsPerBase] > 0");
                });

            migrationBuilder.CreateTable(
                name: "PartnerBanks",
                schema: "transfer",
                columns: table => new
                {
                    Code = table.Column<string>(type: "varchar(11)", unicode: false, maxLength: 11, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PartnerBanks", x => x.Code);
                });

            migrationBuilder.InsertData(
                schema: "transfer",
                table: "ExchangeRates",
                columns: new[] { "Currency", "UnitsPerBase", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[,]
                {
                    { "EUR", 0.92m, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system" },
                    { "GBP", 0.79m, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system" },
                    { "INR", 83m, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system" },
                    { "USD", 1m, new DateTimeOffset(new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system" }
                });

            // Transfers made before cross-currency support were all same-currency.
            // EXEC: the columns are created in the same batch of the generated script, so this must compile later.
            migrationBuilder.Sql("EXEC(N'UPDATE [transfer].[Transfers] SET [DestinationAmount] = [Amount], [DestinationCurrency] = [Currency], [ExchangeRate] = 1;');");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transfers_DestinationAmount",
                schema: "transfer",
                table: "Transfers",
                sql: "[DestinationAmount] > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transfers_ExchangeRate",
                schema: "transfer",
                table: "Transfers",
                sql: "[ExchangeRate] > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ExchangeRates",
                schema: "transfer");

            migrationBuilder.DropTable(
                name: "PartnerBanks",
                schema: "transfer");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transfers_DestinationAmount",
                schema: "transfer",
                table: "Transfers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transfers_ExchangeRate",
                schema: "transfer",
                table: "Transfers");

            migrationBuilder.DropColumn(
                name: "DestinationAmount",
                schema: "transfer",
                table: "Transfers");

            migrationBuilder.DropColumn(
                name: "DestinationCurrency",
                schema: "transfer",
                table: "Transfers");

            migrationBuilder.DropColumn(
                name: "ExchangeRate",
                schema: "transfer",
                table: "Transfers");
        }
    }
}
