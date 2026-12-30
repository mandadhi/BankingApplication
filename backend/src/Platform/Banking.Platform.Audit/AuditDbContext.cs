using Banking.BuildingBlocks.Infrastructure.Persistence;
using Banking.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Banking.Platform.Audit;

/// <summary>Owns the <c>audit</c> schema.</summary>
public sealed class AuditDbContext(DbContextOptions<AuditDbContext> options) : DbContext(options)
{
    public const string Schema = "audit";

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<AuditEntry>(entry =>
        {
            entry.ToTable("AuditEntries", t =>
                t.HasCheckConstraint("CK_AuditEntries_Outcome", "[Outcome] IN (1, 2, 3)"));
            entry.HasKey(e => e.Id);
            entry.Property(e => e.Id).UseIdentityColumn();
            entry.Property(e => e.Action).HasMaxLength(200).IsRequired();
            entry.Property(e => e.Module).HasMaxLength(100).IsRequired();
            entry.Property(e => e.Outcome).HasConversion<byte>();
            entry.Property(e => e.ActorSubjectId).HasMaxLength(200);
            entry.Property(e => e.ResourceId).HasMaxLength(100);
            entry.Property(e => e.CorrelationId).HasMaxLength(64);
            entry.Property(e => e.FailureReason).HasMaxLength(200);
            entry.HasIndex(e => e.OccurredOnUtc);
            entry.HasIndex(e => new { e.ActorSubjectId, e.OccurredOnUtc });
            entry.HasIndex(e => new { e.Module, e.ResourceId });
        });
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        PlatformConventions.Apply(configurationBuilder);
}

public sealed class AuditDbContextFactory : DesignTimeDbContextFactoryBase<AuditDbContext>
{
    protected override string Schema => AuditDbContext.Schema;

    protected override AuditDbContext Create(DbContextOptions<AuditDbContext> options) => new(options);
}
