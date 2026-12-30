using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Banking.Modules.FundTransfer.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// The ledger now belongs to Transaction Management, which imported the rows. The old tables are kept, unused, as
    /// the record of what was imported. Triggers reject writes to them, so an older version of the application fails
    /// loudly instead of keeping a second set of balances.
    /// </summary>
    public partial class LedgerMovedToTransactionManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var table in new[] { "LedgerAccounts", "LedgerEntries" })
            {
                migrationBuilder.Sql($"""
                    EXEC(N'CREATE TRIGGER [transfer].[TR_{table}_Retired] ON [transfer].[{table}] INSTEAD OF INSERT, UPDATE, DELETE AS
                    BEGIN
                        SET NOCOUNT ON;
                        THROW 51001, N''This table is retired. The ledger is in the transactions schema.'', 1;
                    END');
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER [transfer].[TR_LedgerEntries_Retired]; DROP TRIGGER [transfer].[TR_LedgerAccounts_Retired];");
        }
    }
}
