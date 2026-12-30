using Banking.Modules.CustomerManagement.Domain.Customers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Banking.Modules.CustomerManagement.Infrastructure.Persistence.Configurations;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers", t =>
        {
            t.HasCheckConstraint("CK_Customers_KycStatus", "[KycStatus] BETWEEN 1 AND 3");
            t.HasCheckConstraint("CK_Customers_Status", "[Status] BETWEEN 1 AND 4");
            t.HasCheckConstraint("CK_Customers_KycExpiresOn", "[KycExpiresOn] IS NULL OR [KycStatus] = 2");
        });
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.CustomerNumber).HasMaxLength(9).IsFixedLength().IsUnicode(false).IsRequired().ValueGeneratedOnAdd()
            .HasDefaultValueSql($"'C' + RIGHT('0000000' + CAST(NEXT VALUE FOR [{CustomerManagementDbContext.SchemaName}].[{CustomerManagementDbContext.CustomerNumberSequence}] AS varchar(8)), 8)");
        builder.HasIndex(c => c.CustomerNumber).IsUnique();
        builder.Property(c => c.Status).HasConversion<byte>();
        builder.Property(c => c.HomeBranchCode).HasMaxLength(10).IsUnicode(false);
        builder.HasIndex(c => new { c.LastName, c.FirstName });
        builder.HasIndex(c => c.Email);
        builder.HasIndex(c => c.KycExpiresOn).HasFilter("[KycExpiresOn] IS NOT NULL");
        builder.HasMany(c => c.Addresses).WithOne().HasForeignKey(a => a.CustomerId).OnDelete(DeleteBehavior.NoAction);
        builder.Navigation(c => c.Addresses).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(c => c.KycRecords).WithOne().HasForeignKey(r => r.CustomerId).OnDelete(DeleteBehavior.NoAction);
        builder.Navigation(c => c.KycRecords).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(c => c.MailingAddress);
        builder.Property(c => c.FirstName).HasMaxLength(100).IsRequired();
        builder.Property(c => c.LastName).HasMaxLength(100).IsRequired();
        builder.Property(c => c.Email).HasMaxLength(254).IsRequired();
        builder.Property(c => c.Phone).HasMaxLength(20).IsRequired();
        builder.Property(c => c.AddressLine).HasMaxLength(200).IsRequired();
        builder.Property(c => c.City).HasMaxLength(100).IsRequired();
        builder.Property(c => c.PostalCode).HasMaxLength(20).IsRequired();
        builder.Property(c => c.Country).HasMaxLength(100).IsRequired();
        builder.Property(c => c.Occupation).HasMaxLength(100).IsRequired();
        builder.Property(c => c.NationalIdHash).HasMaxLength(64).IsFixedLength().IsUnicode(false).IsRequired();
        builder.HasIndex(c => c.NationalIdHash).IsUnique();
        builder.Property(c => c.NationalIdLast4).HasMaxLength(4).IsUnicode(false).IsRequired();
        builder.Property(c => c.KycStatus).HasConversion<byte>();
        builder.HasIndex(c => c.CreatedAtUtc);
        builder.Property<byte[]>("RowVersion").IsRowVersion();
        builder.Ignore(c => c.FullName);
        builder.Ignore(c => c.DisplayName);
        builder.Ignore(c => c.DomainEvents);
    }
}
