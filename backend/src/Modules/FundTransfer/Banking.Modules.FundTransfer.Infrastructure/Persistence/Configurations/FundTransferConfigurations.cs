using Banking.Modules.FundTransfer.Domain.Banks;
using Banking.Modules.FundTransfer.Domain.Fx;
using Banking.Modules.FundTransfer.Domain.Transfers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Banking.Modules.FundTransfer.Infrastructure.Persistence.Configurations;

internal sealed class TransferConfiguration : IEntityTypeConfiguration<Transfer>
{
    public void Configure(EntityTypeBuilder<Transfer> builder)
    {
        builder.ToTable("Transfers", t =>
        {
            t.HasCheckConstraint("CK_Transfers_Status", "[Status] BETWEEN 1 AND 6");
            t.HasCheckConstraint("CK_Transfers_Type", "[Type] BETWEEN 1 AND 2");
            t.HasCheckConstraint("CK_Transfers_Amount", "[Amount] > 0");
            t.HasCheckConstraint("CK_Transfers_DestinationAmount", "[DestinationAmount] > 0");
            t.HasCheckConstraint("CK_Transfers_ExchangeRate", "[ExchangeRate] > 0");
            t.HasCheckConstraint(
                "CK_Transfers_Destination",
                "([Type] = 1 AND [DestinationAccountId] IS NOT NULL) OR ([Type] = 2 AND [BeneficiaryAccountNumber] IS NOT NULL AND [BankCode] IS NOT NULL)");
        });
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Reference).HasMaxLength(20).IsUnicode(false).IsRequired();
        builder.HasIndex(t => t.Reference).IsUnique();
        builder.Property(t => t.Type).HasConversion<byte>();
        builder.Property(t => t.Status).HasConversion<byte>();
        builder.Property(t => t.SourceAccountMasked).HasMaxLength(40).IsUnicode(false).IsRequired();
        builder.Property(t => t.BranchCode).HasMaxLength(10).IsUnicode(false).IsRequired();
        builder.Property(t => t.DestinationBranchCode).HasMaxLength(10).IsUnicode(false);
        builder.Property(t => t.DestinationAccountMasked).HasMaxLength(40).IsUnicode(false).IsRequired();
        builder.Property(t => t.BeneficiaryName).HasMaxLength(100);
        builder.Property(t => t.BeneficiaryAccountNumber).HasMaxLength(34).IsUnicode(false);
        builder.Property(t => t.BankCode).HasMaxLength(11).IsUnicode(false);
        builder.Property(t => t.BankName).HasMaxLength(100);
        builder.Property(t => t.Currency).HasMaxLength(3).IsFixedLength().IsUnicode(false).IsRequired();
        builder.Property(t => t.DestinationCurrency).HasMaxLength(3).IsFixedLength().IsUnicode(false).IsRequired();
        builder.Property(t => t.ExchangeRate).HasPrecision(18, 8);
        builder.Ignore(t => t.IsCrossCurrency);
        builder.Property(t => t.Remarks).HasMaxLength(Transfer.MaxRemarksLength);
        builder.Property(t => t.InitiatedBy).HasMaxLength(200).IsRequired();
        builder.Property(t => t.ReviewedBy).HasMaxLength(200);
        builder.Property(t => t.FailureReason).HasMaxLength(Transfer.MaxReasonLength);
        builder.Property<byte[]>("RowVersion").IsRowVersion();

        builder.HasIndex(t => new { t.SourceAccountId, t.InitiatedAtUtc });
        builder.HasIndex(t => new { t.SourceCustomerId, t.InitiatedAtUtc });
        builder.HasIndex(t => new { t.DestinationCustomerId, t.InitiatedAtUtc }).HasFilter("[DestinationCustomerId] IS NOT NULL");
        builder.HasIndex(t => new { t.BranchCode, t.Status });
        builder.HasIndex(t => new { t.Status, t.ProcessingStartedAtUtc });
        builder.Ignore(t => t.DomainEvents);
    }
}

internal sealed class ExchangeRateConfiguration : IEntityTypeConfiguration<ExchangeRate>
{
    public void Configure(EntityTypeBuilder<ExchangeRate> builder)
    {
        builder.ToTable("ExchangeRates", t => t.HasCheckConstraint("CK_ExchangeRates_Units", "[UnitsPerBase] > 0"));
        builder.HasKey(r => r.Currency);
        builder.Property(r => r.Currency).HasMaxLength(3).IsFixedLength().IsUnicode(false);
        builder.Property(r => r.UnitsPerBase).HasPrecision(18, 6);
        builder.Property(r => r.UpdatedBy).HasMaxLength(200).IsRequired();
        builder.Property<byte[]>("RowVersion").IsRowVersion();

        // Starting rates so conversions work out of the box. The administrator replaces them; they are not market data.
        var seededAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        builder.HasData(
            new ExchangeRate("USD", 1m, "system", seededAt),
            new ExchangeRate("EUR", 0.92m, "system", seededAt),
            new ExchangeRate("GBP", 0.79m, "system", seededAt),
            new ExchangeRate("INR", 83m, "system", seededAt));
    }
}

internal sealed class PartnerBankConfiguration : IEntityTypeConfiguration<PartnerBank>
{
    public void Configure(EntityTypeBuilder<PartnerBank> builder)
    {
        builder.ToTable("PartnerBanks");
        builder.HasKey(b => b.Code);
        builder.Property(b => b.Code).HasMaxLength(11).IsUnicode(false);
        builder.Property(b => b.Name).HasMaxLength(100).IsRequired();
    }
}
