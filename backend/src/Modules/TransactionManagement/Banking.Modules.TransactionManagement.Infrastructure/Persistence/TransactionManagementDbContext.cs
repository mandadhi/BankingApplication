using Banking.BuildingBlocks.Infrastructure.Persistence;
using Banking.Modules.TransactionManagement.Domain.Auditing;
using Banking.Modules.TransactionManagement.Domain.Ledger;
using Banking.Modules.TransactionManagement.Domain.Limits;
using Banking.Modules.TransactionManagement.Domain.Transactions;
using Banking.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Banking.Modules.TransactionManagement.Infrastructure.Persistence;

/// <summary>Owns the <c>transactions</c> schema: transactions, the double-entry ledger and customer balances.</summary>
public sealed class TransactionManagementDbContext(DbContextOptions<TransactionManagementDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "transactions";

    public DbSet<FinancialTransaction> Transactions => Set<FinancialTransaction>();

    public DbSet<LedgerAccount> LedgerAccounts => Set<LedgerAccount>();

    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();

    public DbSet<TransactionReversal> Reversals => Set<TransactionReversal>();

    public DbSet<TransactionLimit> Limits => Set<TransactionLimit>();

    public DbSet<TransactionAuditLog> AuditLogs => Set<TransactionAuditLog>();

    protected override string Schema => SchemaName;

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnsureAppendOnly();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        EnsureAppendOnly();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TransactionManagementDbContext).Assembly);
    }

    /// <summary>First line of defence; database triggers reject the same changes from anywhere else.</summary>
    private void EnsureAppendOnly()
    {
        var changed = ChangeTracker.Entries().FirstOrDefault(e =>
            (e.State is EntityState.Modified or EntityState.Deleted)
            && (e.Entity is LedgerEntry or TransactionReversal or TransactionAuditLog));
        if (changed is not null)
        {
            throw new InvalidOperationException($"{changed.Entity.GetType().Name} rows are append-only. Post a compensating transaction instead.");
        }
    }
}

public sealed class TransactionManagementDbContextFactory : DesignTimeDbContextFactoryBase<TransactionManagementDbContext>
{
    protected override string Schema => TransactionManagementDbContext.SchemaName;

    protected override TransactionManagementDbContext Create(DbContextOptions<TransactionManagementDbContext> options) => new(options);
}
