using Banking.BuildingBlocks.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Banking.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Base for a business module's DbContext. A module DbContext maps only the module's own tables, in the module's
/// own schema, plus the module's outbox. There is deliberately no shared DbContext spanning modules.
/// </summary>
public abstract class ModuleDbContext(DbContextOptions options) : DbContext(options), IHasOutbox
{
    /// <summary>SQL Server schema owned exclusively by this module.</summary>
    protected abstract string Schema { get; }

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
        base.OnModelCreating(modelBuilder);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        PlatformConventions.Apply(configurationBuilder);
        base.ConfigureConventions(configurationBuilder);
    }
}

/// <summary>Conventions shared by every platform DbContext.</summary>
public static class PlatformConventions
{
    public static void Apply(ModelConfigurationBuilder builder)
    {
        // Monetary values: never floating point. 19,4 covers all ISO 4217 minor units with headroom.
        builder.Properties<decimal>().HavePrecision(19, 4);
        builder.Properties<DateTimeOffset>().HavePrecision(7);
    }
}
