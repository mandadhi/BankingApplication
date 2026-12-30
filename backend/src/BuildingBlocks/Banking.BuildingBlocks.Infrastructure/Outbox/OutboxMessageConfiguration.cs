using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Banking.BuildingBlocks.Infrastructure.Outbox;

/// <summary>Outbox table mapping. The schema comes from the owning module's DbContext default schema.</summary>
public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages", t =>
            t.HasCheckConstraint("CK_OutboxMessages_AttemptCount", "[AttemptCount] >= 0"));
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Type).HasMaxLength(300).IsRequired();
        builder.Property(m => m.Content).IsRequired();
        builder.Property(m => m.CorrelationId).HasMaxLength(64);
        builder.Property(m => m.LastError).HasMaxLength(OutboxMessage.MaxErrorLength);

        // Supports the processor's "oldest unprocessed first" poll without scanning processed rows.
        builder.HasIndex(m => m.OccurredOnUtc)
            .HasDatabaseName("IX_OutboxMessages_Unprocessed")
            .HasFilter("[ProcessedOnUtc] IS NULL");
    }
}
