using Banking.Modules.TransactionManagement.Domain.Auditing;
using Banking.Modules.TransactionManagement.Domain.Ledger;
using Banking.Modules.TransactionManagement.Domain.Limits;
using Banking.Modules.TransactionManagement.Domain.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Banking.Modules.TransactionManagement.Infrastructure.Persistence.Configurations;

internal static class ColumnTypes
{
    public static PropertyBuilder<string> CurrencyCode(this PropertyBuilder<string> property) =>
        property.HasMaxLength(3).IsFixedLength().IsUnicode(false).IsRequired();
}

internal sealed class FinancialTransactionConfiguration : IEntityTypeConfiguration<FinancialTransaction>
{
    public void Configure(EntityTypeBuilder<FinancialTransaction> builder)
    {
        builder.ToTable("Transactions", t =>
        {
            t.HasCheckConstraint("CK_Transactions_Type", "[Type] BETWEEN 1 AND 7");
            t.HasCheckConstraint("CK_Transactions_Status", "[Status] BETWEEN 1 AND 5");
            t.HasCheckConstraint("CK_Transactions_Channel", "[Channel] BETWEEN 1 AND 4");
            t.HasCheckConstraint("CK_Transactions_Amount", "[Amount] > 0 AND [DestinationAmount] > 0");
            t.HasCheckConstraint("CK_Transactions_Accounts", "([SourceAccountId] IS NOT NULL OR [DestinationAccountId] IS NOT NULL) AND ([SourceAccountId] IS NULL OR [DestinationAccountId] IS NULL OR [SourceAccountId] <> [DestinationAccountId])");
            t.HasCheckConstraint("CK_Transactions_Failure", "([Status] = 4 AND [FailureCode] IS NOT NULL) OR ([Status] <> 4 AND [FailureCode] IS NULL)");
        });
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Reference).HasMaxLength(24).IsUnicode(false).IsRequired();
        builder.HasIndex(t => t.Reference).IsUnique();
        builder.Property(t => t.Type).HasConversion<byte>();
        builder.Property(t => t.Status).HasConversion<byte>();
        builder.Property(t => t.Channel).HasConversion<byte>();
        builder.Property(t => t.SourceAccountMasked).HasMaxLength(40).IsUnicode(false);
        builder.Property(t => t.SourceBranchCode).HasMaxLength(10).IsUnicode(false);
        builder.Property(t => t.DestinationAccountMasked).HasMaxLength(40).IsUnicode(false);
        builder.Property(t => t.DestinationBranchCode).HasMaxLength(10).IsUnicode(false);
        builder.Property(t => t.Currency).CurrencyCode();
        builder.Property(t => t.DestinationCurrency).CurrencyCode();
        builder.Property(t => t.Description).HasMaxLength(FinancialTransaction.MaxDescriptionLength);
        builder.Property(t => t.InitiatedBy).HasMaxLength(200).IsRequired();
        builder.Property(t => t.FailureCode).HasMaxLength(60).IsUnicode(false);
        builder.Property(t => t.FailureReason).HasMaxLength(FinancialTransaction.MaxFailureReasonLength);
        builder.Property(t => t.IdempotencyKey).HasMaxLength(64).IsUnicode(false).UseCollation("Latin1_General_100_BIN2");
        builder.Property(t => t.RequestHash).HasMaxLength(64).IsFixedLength().IsUnicode(false);
        builder.Property(t => t.CorrelationId).HasMaxLength(64);
        builder.Property<byte[]>("RowVersion").IsRowVersion();
        builder.Ignore(t => t.IsReversibleKind);
        builder.Ignore(t => t.DomainEvents);

        builder.HasMany(t => t.Entries).WithOne().HasForeignKey(e => e.TransactionId).OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(t => t.Entries).UsePropertyAccessMode(PropertyAccessMode.Field);

        // One result per caller and key, and one posting per external record and kind.
        builder.HasIndex(t => new { t.InitiatedBy, t.IdempotencyKey }).IsUnique().HasFilter("[IdempotencyKey] IS NOT NULL");
        builder.HasIndex(t => new { t.ExternalId, t.Type }).IsUnique().HasFilter("[ExternalId] IS NOT NULL");

        // History and daily-limit lookups.
        builder.HasIndex(t => new { t.SourceAccountId, t.InitiatedAtUtc }).IncludeProperties(t => new { t.Type, t.Status, t.Amount }).HasFilter("[SourceAccountId] IS NOT NULL");
        builder.HasIndex(t => new { t.DestinationAccountId, t.InitiatedAtUtc }).IncludeProperties(t => new { t.Type, t.Status, t.Amount }).HasFilter("[DestinationAccountId] IS NOT NULL");
        builder.HasIndex(t => new { t.SourceCustomerId, t.InitiatedAtUtc }).HasFilter("[SourceCustomerId] IS NOT NULL");
        builder.HasIndex(t => new { t.DestinationCustomerId, t.InitiatedAtUtc }).HasFilter("[DestinationCustomerId] IS NOT NULL");
        builder.HasIndex(t => new { t.SourceBranchCode, t.InitiatedAtUtc });
        builder.HasIndex(t => new { t.DestinationBranchCode, t.InitiatedAtUtc });
        builder.HasIndex(t => t.InitiatedAtUtc);
    }
}

internal sealed class LedgerAccountConfiguration : IEntityTypeConfiguration<LedgerAccount>
{
    public void Configure(EntityTypeBuilder<LedgerAccount> builder)
    {
        builder.ToTable("LedgerAccounts", t =>
        {
            // Customer balances can never be negative, whatever wrote them. Internal accounts keep no balance.
            t.HasCheckConstraint("CK_LedgerAccounts_Balance", "([Kind] = 1 AND [Balance] IS NOT NULL AND [Balance] >= 0) OR ([Kind] = 2 AND [Balance] IS NULL)");
            t.HasCheckConstraint("CK_LedgerAccounts_Code", "([Kind] = 1 AND [Code] IS NULL AND [BranchCode] IS NOT NULL) OR ([Kind] = 2 AND [Code] IS NOT NULL)");
        });
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Kind).HasConversion<byte>();
        builder.Property(a => a.Code).HasMaxLength(20).IsUnicode(false);
        builder.HasIndex(a => a.Code).IsUnique().HasFilter("[Code] IS NOT NULL");
        builder.Property(a => a.Currency).CurrencyCode();
        builder.Property(a => a.BranchCode).HasMaxLength(10).IsUnicode(false);
        builder.Ignore(a => a.AvailableBalance);
        builder.Property<byte[]>("RowVersion").IsRowVersion();

        var openedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        builder.HasData(InternalLedgerAccounts.All.Select(a => new
        {
            a.Id,
            Kind = LedgerAccountKind.Internal,
            a.Code,
            a.Currency,
            OpenedAtUtc = openedAt,
            LastPostedAtUtc = openedAt,
        }));
    }
}

internal sealed class LedgerEntryConfiguration : IEntityTypeConfiguration<LedgerEntry>
{
    public void Configure(EntityTypeBuilder<LedgerEntry> builder)
    {
        builder.ToTable("LedgerEntries", t =>
        {
            t.HasCheckConstraint("CK_LedgerEntries_Direction", "[Direction] BETWEEN 1 AND 2");
            t.HasCheckConstraint("CK_LedgerEntries_Amount", "[Amount] > 0");
            t.HasTrigger("TR_LedgerEntries_AppendOnly");
        });
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Direction).HasConversion<byte>();
        builder.Property(e => e.Currency).CurrencyCode();
        builder.Property(e => e.Description).HasMaxLength(LedgerEntry.MaxDescriptionLength).IsRequired();
        builder.Property(e => e.PostedBy).HasMaxLength(200).IsRequired();
        builder.Ignore(e => e.SignedAmount);
        builder.HasOne<LedgerAccount>().WithMany().HasForeignKey(e => e.LedgerAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.TransactionId, e.LineNumber }).IsUnique();
        builder.HasIndex(e => new { e.LedgerAccountId, e.PostedAtUtc });
    }
}

internal sealed class TransactionReversalConfiguration : IEntityTypeConfiguration<TransactionReversal>
{
    public void Configure(EntityTypeBuilder<TransactionReversal> builder)
    {
        builder.ToTable("TransactionReversals", t => t.HasTrigger("TR_TransactionReversals_AppendOnly"));
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.OriginalReference).HasMaxLength(24).IsUnicode(false).IsRequired();
        builder.Property(r => r.ReversalReference).HasMaxLength(24).IsUnicode(false).IsRequired();
        builder.Property(r => r.Reason).HasMaxLength(TransactionReversal.MaxReasonLength).IsRequired();
        builder.Property(r => r.ReversedBy).HasMaxLength(200).IsRequired();
        builder.HasOne<FinancialTransaction>().WithMany().HasForeignKey(r => r.OriginalTransactionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<FinancialTransaction>().WithMany().HasForeignKey(r => r.ReversalTransactionId).OnDelete(DeleteBehavior.Restrict);

        // The database itself refuses a second reversal.
        builder.HasIndex(r => r.OriginalTransactionId).IsUnique();
        builder.HasIndex(r => r.ReversalTransactionId).IsUnique();
    }
}

internal sealed class TransactionLimitConfiguration : IEntityTypeConfiguration<TransactionLimit>
{
    public void Configure(EntityTypeBuilder<TransactionLimit> builder)
    {
        builder.ToTable("TransactionLimits", t =>
        {
            t.HasCheckConstraint("CK_TransactionLimits_Type", "[Type] BETWEEN 1 AND 3");
            t.HasCheckConstraint("CK_TransactionLimits_Amounts", "[PerTransaction] > 0 AND [Daily] >= [PerTransaction]");
        });
        builder.HasKey(l => new { l.Type, l.Currency });
        builder.Property(l => l.Type).HasConversion<byte>();
        builder.Property(l => l.Currency).CurrencyCode();
        builder.Property(l => l.UpdatedBy).HasMaxLength(200).IsRequired();
        builder.Property<byte[]>("RowVersion").IsRowVersion();

        // Starting limits, in each account's own currency. The administrator changes them.
        var seededAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var currencies = InternalLedgerAccounts.All.Select(a => a.Currency).Distinct().ToList();
        builder.HasData(currencies.SelectMany(c => new[]
        {
            new TransactionLimit(TransactionType.Deposit, c, 1_000_000m, 5_000_000m, "system", seededAt),
            new TransactionLimit(TransactionType.Withdrawal, c, 1_000_000m, 2_000_000m, "system", seededAt),
            new TransactionLimit(TransactionType.Transfer, c, 50_000m, 50_000m, "system", seededAt),
        }));
    }
}

internal sealed class TransactionAuditLogConfiguration : IEntityTypeConfiguration<TransactionAuditLog>
{
    public void Configure(EntityTypeBuilder<TransactionAuditLog> builder)
    {
        builder.ToTable("TransactionAuditLogs", t => t.HasTrigger("TR_TransactionAuditLogs_AppendOnly"));
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Action).HasConversion<byte>();
        builder.Property(a => a.Reference).HasMaxLength(24).IsUnicode(false);
        builder.Property(a => a.Actor).HasMaxLength(200).IsRequired();
        builder.Property(a => a.Details).HasMaxLength(TransactionAuditLog.MaxDetailsLength);
        builder.Property(a => a.CorrelationId).HasMaxLength(64);
        builder.HasOne<FinancialTransaction>().WithMany().HasForeignKey(a => a.TransactionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => new { a.TransactionId, a.OccurredAtUtc });
        builder.HasIndex(a => a.OccurredAtUtc);
    }
}
