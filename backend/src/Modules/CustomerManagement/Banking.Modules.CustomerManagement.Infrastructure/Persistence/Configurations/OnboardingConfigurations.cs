using Banking.Modules.CustomerManagement.Domain.Auditing;
using Banking.Modules.CustomerManagement.Domain.Customers;
using Banking.Modules.CustomerManagement.Domain.Notifications;
using Banking.Modules.CustomerManagement.Infrastructure.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Banking.Modules.CustomerManagement.Infrastructure.Persistence.Configurations;

internal static class Lengths
{
    /// <summary>Subject ids, as in the other modules.</summary>
    public const int Actor = 200;
    public const int Branch = 10;
}

internal sealed class CustomerAddressConfiguration : IEntityTypeConfiguration<CustomerAddress>
{
    public void Configure(EntityTypeBuilder<CustomerAddress> builder)
    {
        builder.ToTable("CustomerAddresses");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.AddressLine).HasMaxLength(200).IsRequired();
        builder.Property(a => a.City).HasMaxLength(100).IsRequired();
        builder.Property(a => a.PostalCode).HasMaxLength(20).IsRequired();
        builder.Property(a => a.Country).HasMaxLength(100).IsRequired();

        // One current mailing address; ended ones stay as history.
        builder.HasIndex(a => a.CustomerId).IsUnique().HasFilter("[ValidToUtc] IS NULL").HasDatabaseName("IX_CustomerAddresses_Current");
    }
}

internal sealed class CustomerKycRecordConfiguration : IEntityTypeConfiguration<CustomerKycRecord>
{
    public void Configure(EntityTypeBuilder<CustomerKycRecord> builder)
    {
        builder.ToTable("CustomerKycRecords", t =>
        {
            t.HasCheckConstraint("CK_CustomerKycRecords_Status", "[Status] BETWEEN 1 AND 3");
            t.HasCheckConstraint("CK_CustomerKycRecords_Basis", "[Basis] BETWEEN 1 AND 4");
        });
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.Status).HasConversion<byte>();
        builder.Property(r => r.Basis).HasConversion<byte>();
        builder.Property(r => r.Reason).HasMaxLength(CustomerDocument.MaxReasonLength);
        builder.Property(r => r.DecidedBy).HasMaxLength(Lengths.Actor).IsRequired();
        builder.HasIndex(r => new { r.CustomerId, r.DecidedAtUtc });
    }
}

internal sealed class CustomerDocumentConfiguration : IEntityTypeConfiguration<CustomerDocument>
{
    public void Configure(EntityTypeBuilder<CustomerDocument> builder)
    {
        builder.ToTable("CustomerDocuments", t =>
        {
            t.HasCheckConstraint("CK_CustomerDocuments_Category", "[Category] BETWEEN 1 AND 2");
            t.HasCheckConstraint("CK_CustomerDocuments_Status", "[Status] BETWEEN 1 AND 3");
            t.HasCheckConstraint("CK_CustomerDocuments_IdentityExpires", "[Category] <> 1 OR [ExpiresOn] IS NOT NULL");
            t.HasCheckConstraint("CK_CustomerDocuments_Reviewed", "[Status] = 1 OR ([ReviewedBy] IS NOT NULL AND [ReviewedAtUtc] IS NOT NULL)");
            t.HasCheckConstraint("CK_CustomerDocuments_Rejected", "[Status] <> 3 OR [RejectionReason] IS NOT NULL");
        });
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.Category).HasConversion<byte>();
        builder.Property(d => d.Type).HasConversion<byte>();
        builder.Property(d => d.Status).HasConversion<byte>();
        builder.Property(d => d.NumberLast4).HasMaxLength(4).IsUnicode(false);
        builder.Property(d => d.FileName).HasMaxLength(CustomerDocument.MaxFileNameLength).IsRequired();
        builder.Property(d => d.ContentType).HasMaxLength(50).IsUnicode(false).IsRequired();
        builder.Property(d => d.Sha256).HasMaxLength(64).IsFixedLength().IsUnicode(false).IsRequired();
        builder.Property(d => d.UploadedBy).HasMaxLength(Lengths.Actor).IsRequired();
        builder.Property(d => d.ReviewedBy).HasMaxLength(Lengths.Actor);
        builder.Property(d => d.RejectionReason).HasMaxLength(CustomerDocument.MaxReasonLength);
        builder.Property<byte[]>("RowVersion").IsRowVersion();
        builder.Ignore(d => d.DomainEvents);
        builder.HasOne<Customer>().WithMany().HasForeignKey(d => d.CustomerId).OnDelete(DeleteBehavior.NoAction);
    }
}

internal sealed class CustomerDocumentContentConfiguration : IEntityTypeConfiguration<CustomerDocumentContent>
{
    public void Configure(EntityTypeBuilder<CustomerDocumentContent> builder)
    {
        builder.ToTable("CustomerDocumentContents");
        builder.HasKey(c => c.DocumentId);
        builder.Property(c => c.DocumentId).ValueGeneratedNever();
        builder.Property(c => c.Nonce).HasMaxLength(12).IsFixedLength().IsRequired();
        builder.Property(c => c.Tag).HasMaxLength(16).IsFixedLength().IsRequired();
        builder.Property(c => c.Ciphertext).IsRequired();
        builder.HasOne<CustomerDocument>().WithOne().HasForeignKey<CustomerDocumentContent>(c => c.DocumentId).OnDelete(DeleteBehavior.NoAction);
    }
}

internal sealed class CustomerApplicationConfiguration : IEntityTypeConfiguration<CustomerApplication>
{
    public void Configure(EntityTypeBuilder<CustomerApplication> builder)
    {
        builder.ToTable("CustomerApplications", t =>
        {
            t.HasCheckConstraint("CK_CustomerApplications_Status", "[Status] BETWEEN 1 AND 6");
            t.HasCheckConstraint("CK_CustomerApplications_Channel", "[Channel] BETWEEN 1 AND 2");
            t.HasCheckConstraint("CK_CustomerApplications_DecidedAt", "([Status] >= 4 AND [DecidedAtUtc] IS NOT NULL) OR ([Status] < 4 AND [DecidedAtUtc] IS NULL)");
        });
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.BranchCode).HasMaxLength(Lengths.Branch).IsUnicode(false).IsRequired();
        builder.Property(a => a.Channel).HasConversion<byte>();
        builder.Property(a => a.Status).HasConversion<byte>();
        builder.Property(a => a.SubmittedBy).HasMaxLength(Lengths.Actor).IsRequired();
        builder.Property(a => a.ReviewedBy).HasMaxLength(Lengths.Actor);
        builder.Property(a => a.Note).HasMaxLength(CustomerApplication.MaxNoteLength);
        builder.Property<byte[]>("RowVersion").IsRowVersion();
        builder.Ignore(a => a.IsOpen);
        builder.Ignore(a => a.DomainEvents);
        builder.HasOne<Customer>().WithMany().HasForeignKey(a => a.CustomerId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(a => a.CustomerId);
        builder.HasIndex(a => a.CustomerId, "IX_CustomerApplications_OneOpen").IsUnique().HasFilter("[Status] <= 3");
        builder.HasIndex(a => new { a.BranchCode, a.Status, a.SubmittedAtUtc });
        builder.HasMany(a => a.History).WithOne().HasForeignKey(h => h.ApplicationId).OnDelete(DeleteBehavior.NoAction);
        builder.Navigation(a => a.History).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class CustomerApplicationEventConfiguration : IEntityTypeConfiguration<CustomerApplicationEvent>
{
    public void Configure(EntityTypeBuilder<CustomerApplicationEvent> builder)
    {
        builder.ToTable("CustomerApplicationHistory");
        builder.HasKey(h => h.Id);
        builder.Property(h => h.Id).ValueGeneratedNever();
        builder.Property(h => h.FromStatus).HasConversion<byte?>();
        builder.Property(h => h.ToStatus).HasConversion<byte>();
        builder.Property(h => h.Note).HasMaxLength(CustomerApplication.MaxNoteLength);
        builder.Property(h => h.Actor).HasMaxLength(Lengths.Actor).IsRequired();
    }
}

internal sealed class CustomerRelationshipConfiguration : IEntityTypeConfiguration<CustomerRelationship>
{
    public void Configure(EntityTypeBuilder<CustomerRelationship> builder)
    {
        builder.ToTable("CustomerRelationships", t => t.HasCheckConstraint(
            "CK_CustomerRelationships_Ended",
            "([EndedAtUtc] IS NULL AND [EndedBy] IS NULL AND [EndReason] IS NULL) OR ([EndedAtUtc] IS NOT NULL AND [EndedBy] IS NOT NULL AND [EndReason] IS NOT NULL)"));
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Property(r => r.StartedBy).HasMaxLength(Lengths.Actor).IsRequired();
        builder.Property(r => r.EndedBy).HasMaxLength(Lengths.Actor);
        builder.Property(r => r.EndReason).HasMaxLength(CustomerRelationship.MaxReasonLength);
        builder.Property<byte[]>("RowVersion").IsRowVersion();
        builder.Ignore(r => r.DomainEvents);
        builder.HasOne<Customer>().WithMany().HasForeignKey(r => r.CustomerId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(r => r.CustomerId);
        builder.HasIndex(r => r.AccountId);
        builder.HasIndex(r => new { r.AccountId, r.CustomerId }).IsUnique().HasFilter("[EndedAtUtc] IS NULL");
    }
}

internal sealed class CustomerAuditLogConfiguration : IEntityTypeConfiguration<CustomerAuditLog>
{
    public void Configure(EntityTypeBuilder<CustomerAuditLog> builder)
    {
        builder.ToTable("CustomerAuditLogs");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.Action).HasConversion<byte>();
        builder.Property(a => a.Details).HasMaxLength(CustomerAuditLog.MaxDetailsLength);
        builder.Property(a => a.Actor).HasMaxLength(Lengths.Actor).IsRequired();
        builder.Property(a => a.CorrelationId).HasMaxLength(64);
        builder.HasOne<Customer>().WithMany().HasForeignKey(a => a.CustomerId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(a => new { a.CustomerId, a.OccurredAtUtc });
    }
}

internal sealed class CustomerNotificationConfiguration : IEntityTypeConfiguration<CustomerNotification>
{
    public void Configure(EntityTypeBuilder<CustomerNotification> builder)
    {
        builder.ToTable("CustomerNotifications");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.Kind).HasConversion<byte>();
        builder.Property(n => n.Detail).HasMaxLength(CustomerNotification.MaxDetailLength);
        builder.HasOne<Customer>().WithMany().HasForeignKey(n => n.CustomerId).OnDelete(DeleteBehavior.NoAction);
        builder.HasIndex(n => n.SourceId).IsUnique();
        builder.HasIndex(n => new { n.CustomerId, n.CreatedAtUtc });
    }
}
