using Banking.BuildingBlocks.Infrastructure.Persistence;
using Banking.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Banking.Platform.Settings;

/// <summary>An administrator's value for one setting. Settings without a row use their default.</summary>
public sealed class BankSettingValue
{
    private BankSettingValue()
    {
    }

    public BankSettingValue(string key, string value, string updatedBy, DateTimeOffset updatedAtUtc)
    {
        Key = key;
        Set(value, updatedBy, updatedAtUtc);
    }

    public string Key { get; private set; } = string.Empty;

    public string Value { get; private set; } = string.Empty;

    public string UpdatedBy { get; private set; } = string.Empty;

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public void Set(string value, string updatedBy, DateTimeOffset updatedAtUtc)
    {
        Value = value;
        UpdatedBy = updatedBy;
        UpdatedAtUtc = updatedAtUtc;
    }
}

/// <summary>Owns the <c>settings</c> schema.</summary>
public sealed class SettingsDbContext(DbContextOptions<SettingsDbContext> options) : DbContext(options)
{
    public const string Schema = "settings";

    public DbSet<BankSettingValue> Values => Set<BankSettingValue>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<BankSettingValue>(value =>
        {
            value.ToTable("BankSettings");
            value.HasKey(v => v.Key);
            value.Property(v => v.Key).HasMaxLength(100).IsUnicode(false);
            value.Property(v => v.Value).HasMaxLength(100).IsRequired();
            value.Property(v => v.UpdatedBy).HasMaxLength(200).IsRequired();
            value.Property<byte[]>("RowVersion").IsRowVersion();
        });
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        PlatformConventions.Apply(configurationBuilder);
}

public sealed class SettingsDbContextFactory : DesignTimeDbContextFactoryBase<SettingsDbContext>
{
    protected override string Schema => SettingsDbContext.Schema;

    protected override SettingsDbContext Create(DbContextOptions<SettingsDbContext> options) => new(options);
}
