using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Banking.Modules.TransactionManagement.Infrastructure.Persistence.Migrations
{
    /// <summary>
    /// One-off import of the single-entry ledger Fund Transfer used to own. Every balance and entry is copied
    /// (identifiers, balances after each entry and dates included), and the bank's side of each posting is added so the
    /// history is double entry. The import checks itself and rolls back completely if anything does not add up.
    /// Does nothing on a new database. Stop the application before running it on an existing one.
    /// </summary>
    public partial class ImportFundTransferLedger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(ImportSql);
            migrationBuilder.Sql(LimitSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("THROW 51002, N'The ledger import cannot be undone automatically. Restore the backup taken before the upgrade.', 1;");
        }

        // Legacy Kind: 1 opening, 2 deposit, 3 withdrawal, 4 transfer in, 5 transfer out, 6 interbank out, 7 interbank return.
        private const string ImportSql = """
            IF OBJECT_ID(N'[transfer].[LedgerEntries]') IS NOT NULL AND OBJECT_ID(N'[transfer].[LedgerAccounts]') IS NOT NULL
                AND OBJECT_ID(N'[transfer].[Transfers]') IS NOT NULL AND OBJECT_ID(N'[account].[BankAccounts]') IS NOT NULL
            BEGIN
                DECLARE @now datetimeoffset(7) = SYSUTCDATETIME();

                -- Hold the old ledger still until the import commits.
                DECLARE @accounts int = (SELECT COUNT(*) FROM [transfer].[LedgerAccounts] WITH (TABLOCKX, HOLDLOCK));
                DECLARE @entries int = (SELECT COUNT(*) FROM [transfer].[LedgerEntries] WITH (TABLOCKX, HOLDLOCK));

                IF EXISTS (SELECT 1 FROM [transfer].[LedgerAccounts] l
                           LEFT JOIN (SELECT [AccountId], SUM([Amount]) AS [Total] FROM [transfer].[LedgerEntries] GROUP BY [AccountId]) e ON e.[AccountId] = l.[AccountId]
                           WHERE l.[Balance] <> ISNULL(e.[Total], 0))
                    THROW 51010, N'Ledger import stopped: a balance does not equal the sum of its entries.', 1;
                IF EXISTS (SELECT 1 FROM [transfer].[LedgerAccounts] l WHERE NOT EXISTS (SELECT 1 FROM [account].[BankAccounts] b WHERE b.[Id] = l.[AccountId]))
                    THROW 51011, N'Ledger import stopped: a ledger account has no bank account.', 1;
                IF EXISTS (SELECT 1 FROM [transfer].[LedgerEntries] e WHERE NOT EXISTS (SELECT 1 FROM [transactions].[LedgerAccounts] i WHERE i.[Code] = 'CASH-' + e.[Currency]))
                    THROW 51012, N'Ledger import stopped: an entry uses an unsupported currency.', 1;
                IF EXISTS (SELECT 1 FROM [transfer].[LedgerEntries] e
                           WHERE e.[Kind] = 4 AND (SELECT COUNT(*) FROM [transfer].[LedgerEntries] o WHERE o.[TransferId] = e.[TransferId] AND o.[Kind] = 5) <> 1)
                   OR EXISTS (SELECT 1 FROM [transfer].[LedgerEntries] e
                              WHERE e.[Kind] = 5 AND (SELECT COUNT(*) FROM [transfer].[LedgerEntries] i WHERE i.[TransferId] = e.[TransferId] AND i.[Kind] = 4) <> 1)
                   OR EXISTS (SELECT 1 FROM [transfer].[LedgerEntries] e
                              WHERE e.[Kind] = 7 AND (SELECT COUNT(*) FROM [transfer].[LedgerEntries] o WHERE o.[TransferId] = e.[TransferId] AND o.[Kind] = 6 AND o.[Amount] = -e.[Amount] AND o.[AccountId] = e.[AccountId]) <> 1)
                    THROW 51013, N'Ledger import stopped: a transfer is missing one of its entries.', 1;

                INSERT INTO [transactions].[LedgerAccounts] ([Id], [Kind], [Currency], [BranchCode], [Balance], [OpenedAtUtc], [LastPostedAtUtc])
                SELECT [AccountId], 1, [Currency], [BranchCode], [Balance], [OpenedAtUtc], [LastPostedAtUtc] FROM [transfer].[LedgerAccounts];

                -- One transaction per entry, except that both sides of an internal transfer share one.
                SELECT e.[Id] AS [EntryId], i.[Id] AS [InEntryId], NEWID() AS [TransactionId],
                       'TXN' + CONVERT(char(6), e.[PostedAtUtc], 12) + LEFT(REPLACE(CONVERT(char(36), NEWID()), '-', ''), 10) AS [Reference],
                       e.[Kind], e.[TransferId], e.[AccountId], i.[AccountId] AS [InAccountId],
                       ABS(e.[Amount]) AS [Amount], e.[Currency], ISNULL(i.[Amount], ABS(e.[Amount])) AS [InAmount], ISNULL(i.[Currency], e.[Currency]) AS [InCurrency],
                       e.[BalanceAfter], i.[BalanceAfter] AS [InBalanceAfter], e.[Description], i.[Description] AS [InDescription], e.[PostedBy], e.[PostedAtUtc]
                INTO #Import
                FROM [transfer].[LedgerEntries] e
                LEFT JOIN [transfer].[LedgerEntries] i ON e.[Kind] = 5 AND i.[Kind] = 4 AND i.[TransferId] = e.[TransferId]
                WHERE e.[Kind] <> 4;

                INSERT INTO [transactions].[Transactions]
                    ([Id], [Reference], [Type], [Status], [Channel],
                     [SourceAccountId], [SourceCustomerId], [SourceAccountMasked], [SourceBranchCode],
                     [DestinationAccountId], [DestinationCustomerId], [DestinationAccountMasked], [DestinationBranchCode],
                     [Amount], [Currency], [DestinationAmount], [DestinationCurrency], [Description], [InitiatedBy], [InitiatedAtUtc], [CompletedAtUtc], [ExternalId])
                SELECT m.[TransactionId], m.[Reference],
                       CASE m.[Kind] WHEN 1 THEN 7 WHEN 2 THEN 1 WHEN 3 THEN 2 WHEN 5 THEN 3 WHEN 6 THEN 5 ELSE 6 END,
                       CASE WHEN m.[Kind] = 6 AND EXISTS (SELECT 1 FROM #Import r WHERE r.[Kind] = 7 AND r.[TransferId] = m.[TransferId]) THEN 5 ELSE 3 END,
                       CASE m.[Kind] WHEN 1 THEN 4 WHEN 2 THEN 1 WHEN 3 THEN 1 WHEN 5 THEN 2 ELSE 3 END,
                       s.[Id], s.[CustomerId], CASE WHEN s.[Id] IS NOT NULL THEN REPLICATE('*', LEN(s.[AccountNumber]) - 4) + RIGHT(RTRIM(s.[AccountNumber]), 4) END, s.[BranchCode],
                       d.[Id], d.[CustomerId], CASE WHEN d.[Id] IS NOT NULL THEN REPLICATE('*', LEN(d.[AccountNumber]) - 4) + RIGHT(RTRIM(d.[AccountNumber]), 4) END, d.[BranchCode],
                       m.[Amount], m.[Currency], m.[InAmount], m.[InCurrency],
                       CASE WHEN m.[TransferId] IS NULL THEN LEFT(m.[Description], 140) ELSE t.[Remarks] END,
                       m.[PostedBy], m.[PostedAtUtc], m.[PostedAtUtc], m.[TransferId]
                FROM #Import m
                LEFT JOIN [account].[BankAccounts] s ON m.[Kind] IN (3, 5, 6) AND s.[Id] = m.[AccountId]
                LEFT JOIN [account].[BankAccounts] d ON d.[Id] = CASE WHEN m.[Kind] IN (1, 2, 7) THEN m.[AccountId] WHEN m.[Kind] = 5 THEN m.[InAccountId] END
                LEFT JOIN [transfer].[Transfers] t ON t.[Id] = m.[TransferId];

                -- The customers' entries, unchanged.
                INSERT INTO [transactions].[LedgerEntries]
                    ([Id], [TransactionId], [LineNumber], [LedgerAccountId], [Direction], [Amount], [Currency], [BalanceAfter], [Description], [PostedBy], [PostedAtUtc])
                SELECT [EntryId], [TransactionId], CASE WHEN [Kind] IN (1, 2, 7) THEN 2 ELSE 1 END, [AccountId],
                       CASE WHEN [Kind] IN (1, 2, 7) THEN 2 ELSE 1 END, [Amount], [Currency], [BalanceAfter], [Description], [PostedBy], [PostedAtUtc]
                FROM #Import
                UNION ALL
                SELECT [InEntryId], [TransactionId], CASE WHEN [Currency] = [InCurrency] THEN 2 ELSE 4 END, [InAccountId],
                       2, [InAmount], [InCurrency], [InBalanceAfter], [InDescription], [PostedBy], [PostedAtUtc]
                FROM #Import WHERE [Kind] = 5;

                -- The bank's side: opening balances, cash and clearing.
                INSERT INTO [transactions].[LedgerEntries]
                    ([Id], [TransactionId], [LineNumber], [LedgerAccountId], [Direction], [Amount], [Currency], [Description], [PostedBy], [PostedAtUtc])
                SELECT NEWID(), m.[TransactionId], CASE WHEN m.[Kind] IN (1, 2, 7) THEN 1 ELSE 2 END, i.[Id],
                       CASE WHEN m.[Kind] IN (1, 2, 7) THEN 1 ELSE 2 END, m.[Amount], m.[Currency], m.[Description], m.[PostedBy], m.[PostedAtUtc]
                FROM #Import m
                JOIN [transactions].[LedgerAccounts] i ON i.[Code] = CASE m.[Kind] WHEN 1 THEN 'OPENING-' WHEN 2 THEN 'CASH-' WHEN 3 THEN 'CASH-' ELSE 'CLEARING-' END + m.[Currency]
                WHERE m.[Kind] <> 5;

                -- The bank's currency position for transfers that converted money.
                INSERT INTO [transactions].[LedgerEntries]
                    ([Id], [TransactionId], [LineNumber], [LedgerAccountId], [Direction], [Amount], [Currency], [Description], [PostedBy], [PostedAtUtc])
                SELECT NEWID(), m.[TransactionId], v.[Line], i.[Id], v.[Direction], v.[Amount], v.[Currency], v.[Description], m.[PostedBy], m.[PostedAtUtc]
                FROM #Import m
                CROSS APPLY (VALUES (2, 2, m.[Amount], m.[Currency], m.[Description]), (3, 1, m.[InAmount], m.[InCurrency], m.[InDescription])) v ([Line], [Direction], [Amount], [Currency], [Description])
                JOIN [transactions].[LedgerAccounts] i ON i.[Code] = 'FX-' + v.[Currency]
                WHERE m.[Kind] = 5 AND m.[Currency] <> m.[InCurrency];

                INSERT INTO [transactions].[TransactionReversals]
                    ([Id], [OriginalTransactionId], [OriginalReference], [ReversalTransactionId], [ReversalReference], [Reason], [ReversedBy], [ReversedAtUtc])
                SELECT NEWID(), o.[TransactionId], o.[Reference], r.[TransactionId], r.[Reference], r.[Description], r.[PostedBy], r.[PostedAtUtc]
                FROM #Import r JOIN #Import o ON o.[TransferId] = r.[TransferId] AND o.[Kind] = 6
                WHERE r.[Kind] = 7;

                IF @entries <> (SELECT COUNT(*) FROM [transactions].[LedgerEntries] WHERE [BalanceAfter] IS NOT NULL)
                   OR @accounts <> (SELECT COUNT(*) FROM [transactions].[LedgerAccounts] WHERE [Kind] = 1)
                   OR EXISTS (SELECT 1 FROM [transactions].[LedgerEntries] GROUP BY [TransactionId], [Currency]
                              HAVING SUM(CASE WHEN [Direction] = 2 THEN [Amount] ELSE -[Amount] END) <> 0)
                   OR EXISTS (SELECT 1 FROM [transactions].[LedgerAccounts] a
                              LEFT JOIN (SELECT [LedgerAccountId], SUM(CASE WHEN [Direction] = 2 THEN [Amount] ELSE -[Amount] END) AS [Total]
                                         FROM [transactions].[LedgerEntries] GROUP BY [LedgerAccountId]) e ON e.[LedgerAccountId] = a.[Id]
                              WHERE a.[Kind] = 1 AND a.[Balance] <> ISNULL(e.[Total], 0))
                    THROW 51014, N'Ledger import stopped: the imported ledger does not match the original.', 1;

                IF @entries > 0
                    INSERT INTO [transactions].[TransactionAuditLogs] ([Id], [Action], [Actor], [Details], [OccurredAtUtc])
                    VALUES (NEWID(), 5, N'migration', CONCAT(N'Imported ', @entries, N' entries of ', @accounts, N' accounts from the Fund Transfer ledger.'), @now);

                DROP TABLE #Import;
            END;
            """;

        // Keep a daily transfer limit the administrator chose under the old bank setting.
        private const string LimitSql = """
            IF OBJECT_ID(N'[settings].[BankSettings]') IS NOT NULL
            BEGIN
                UPDATE l SET [PerTransaction] = v.[Amount], [Daily] = v.[Amount], [UpdatedBy] = s.[UpdatedBy], [UpdatedAtUtc] = s.[UpdatedAtUtc]
                FROM [transactions].[TransactionLimits] l
                CROSS JOIN [settings].[BankSettings] s
                CROSS APPLY (SELECT TRY_CONVERT(decimal(19,4), s.[Value]) AS [Amount]) v
                WHERE l.[Type] = 3 AND s.[Key] = N'transfers.dailyLimit' AND v.[Amount] > 0;
            END;
            """;
    }
}
