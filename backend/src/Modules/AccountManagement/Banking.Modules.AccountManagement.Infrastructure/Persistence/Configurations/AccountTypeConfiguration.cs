using Banking.Modules.AccountManagement.Domain.AccountTypes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Banking.Modules.AccountManagement.Infrastructure.Persistence.Configurations;

internal sealed class AccountTypeConfiguration : IEntityTypeConfiguration<AccountType>
{
    public void Configure(EntityTypeBuilder<AccountType> builder)
    {
        builder.ToTable("AccountTypes", t => t.HasCheckConstraint("CK_AccountTypes_Category", "[Category] BETWEEN 1 AND 3"));
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).HasColumnName("Code").HasMaxLength(20).IsUnicode(false).ValueGeneratedNever();
        builder.Property(t => t.Name).HasMaxLength(100).IsRequired();
        builder.HasIndex(t => t.Name).IsUnique();
        builder.Property(t => t.Category).HasConversion<byte>();

        // Reference data: part of the schema in every environment, versioned through migrations.
        builder.HasData(
            new { Id = "SAVINGS", Name = "Savings Account", Category = AccountCategory.Savings, IsActive = true },
            new { Id = "CURRENT", Name = "Current Account", Category = AccountCategory.Current, IsActive = true },
            new { Id = "SALARY", Name = "Salary Account", Category = AccountCategory.Salary, IsActive = true });
    }
}
