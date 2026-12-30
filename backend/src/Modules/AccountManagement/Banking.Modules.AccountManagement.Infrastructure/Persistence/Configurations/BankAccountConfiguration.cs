using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.AccountTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Banking.Modules.AccountManagement.Infrastructure.Persistence.Configurations;

internal sealed class BankAccountConfiguration : IEntityTypeConfiguration<BankAccount>
{
    public void Configure(EntityTypeBuilder<BankAccount> builder)
    {
        builder.ToTable("BankAccounts", t =>
        {
            t.HasCheckConstraint("CK_BankAccounts_Status", "[Status] BETWEEN 1 AND 5");
            t.HasCheckConstraint("CK_BankAccounts_Currency", "LEN([Currency]) = 3");
            t.HasCheckConstraint("CK_BankAccounts_ClosedAt", "([Status] = 4 AND [ClosedAtUtc] IS NOT NULL) OR ([Status] <> 4 AND [ClosedAtUtc] IS NULL)");
            t.HasCheckConstraint("CK_BankAccounts_ActivatedAt", "[Status] IN (1, 5) OR [ActivatedAtUtc] IS NOT NULL");
        });

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).HasConversion(Converters.AccountId).ValueGeneratedNever();

        builder.Property(a => a.AccountNumber)
            .HasConversion(Converters.AccountNumber)
            .HasMaxLength(AccountIdentifier.Length)
            .IsFixedLength()
            .IsUnicode(false)
            .IsRequired();
        builder.HasIndex(a => a.AccountNumber).IsUnique();

        builder.Property(a => a.CustomerId).HasConversion(Converters.CustomerId).IsRequired();
        builder.HasIndex(a => a.CustomerId);

        builder.Property(a => a.AccountTypeCode).HasMaxLength(20).IsUnicode(false).IsRequired();
        builder.HasOne<AccountType>()
            .WithMany()
            .HasForeignKey(a => a.AccountTypeCode)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(a => a.Currency).HasConversion(Converters.Currency).HasMaxLength(3).IsFixedLength().IsUnicode(false).IsRequired();
        builder.Property(a => a.Branch).HasConversion(Converters.Branch).HasColumnName("BranchCode").HasMaxLength(10).IsUnicode(false).IsRequired();
        builder.HasIndex(a => new { a.Branch, a.Status }).HasDatabaseName("IX_BankAccounts_BranchCode_Status");

        builder.Property(a => a.Status).HasConversion<byte>().IsRequired();
        builder.Property(a => a.RequestedBy).HasMaxLength(BankAccount.MaxActorLength).IsRequired();

        // Optimistic concurrency: every update is conditioned on the row version read.
        builder.Property<byte[]>("RowVersion").IsRowVersion();

        builder.HasMany(a => a.StatusHistory)
            .WithOne()
            .HasForeignKey(h => h.AccountId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(a => a.StatusHistory).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(a => a.ClosureRequests)
            .WithOne()
            .HasForeignKey(r => r.AccountId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Navigation(a => a.ClosureRequests).UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.Ignore(a => a.DomainEvents);
    }
}
