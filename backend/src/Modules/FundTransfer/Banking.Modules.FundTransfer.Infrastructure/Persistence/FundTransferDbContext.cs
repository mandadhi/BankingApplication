using Banking.BuildingBlocks.Infrastructure.Persistence;
using Banking.Modules.FundTransfer.Domain.Transfers;
using Microsoft.EntityFrameworkCore;

namespace Banking.Modules.FundTransfer.Infrastructure.Persistence;

/// <summary>Owns the <c>transfer</c> schema: transfers, exchange rates and partner banks. The ledger is in Transaction Management.</summary>
public sealed class FundTransferDbContext(DbContextOptions<FundTransferDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "transfer";

    public DbSet<Transfer> Transfers => Set<Transfer>();

    public DbSet<Domain.Fx.ExchangeRate> ExchangeRates => Set<Domain.Fx.ExchangeRate>();

    public DbSet<Domain.Banks.PartnerBank> PartnerBanks => Set<Domain.Banks.PartnerBank>();

    protected override string Schema => SchemaName;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FundTransferDbContext).Assembly);
    }
}

public sealed class FundTransferDbContextFactory : Banking.Platform.Persistence.DesignTimeDbContextFactoryBase<FundTransferDbContext>
{
    protected override string Schema => FundTransferDbContext.SchemaName;

    protected override FundTransferDbContext Create(DbContextOptions<FundTransferDbContext> options) => new(options);
}
