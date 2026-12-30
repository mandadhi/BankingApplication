using Banking.Modules.AccountManagement.Domain.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Banking.Modules.AccountManagement.Infrastructure.Persistence.Configurations;

internal sealed class AccountStatusHistoryConfiguration : IEntityTypeConfiguration<AccountStatusHistory>
{
    public void Configure(EntityTypeBuilder<AccountStatusHistory> builder)
    {
        builder.ToTable("AccountStatusHistory", t =>
        {
            t.HasCheckConstraint("CK_AccountStatusHistory_ToStatus", "[ToStatus] BETWEEN 1 AND 5");
            t.HasCheckConstraint("CK_AccountStatusHistory_FromStatus", "[FromStatus] IS NULL OR [FromStatus] BETWEEN 1 AND 5");
        });
        builder.HasKey(h => h.Id);
        builder.Property(h => h.Id).ValueGeneratedNever();
        builder.Property(h => h.AccountId).HasConversion(Converters.AccountId);
        builder.Property(h => h.FromStatus).HasConversion<byte?>();
        builder.Property(h => h.ToStatus).HasConversion<byte>();
        builder.Property(h => h.Reason).HasMaxLength(BankAccount.MaxReasonLength);
        builder.Property(h => h.ChangedBy).HasMaxLength(BankAccount.MaxActorLength).IsRequired();
        builder.HasIndex(h => new { h.AccountId, h.ChangedAtUtc });
    }
}
