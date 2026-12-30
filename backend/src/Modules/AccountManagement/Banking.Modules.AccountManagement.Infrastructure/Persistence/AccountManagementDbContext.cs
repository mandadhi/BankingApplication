using Banking.BuildingBlocks.Infrastructure.Persistence;
using Banking.Modules.AccountManagement.Domain.Accounts;
using Banking.Modules.AccountManagement.Domain.AccountTypes;
using Microsoft.EntityFrameworkCore;

namespace Banking.Modules.AccountManagement.Infrastructure.Persistence;

/// <summary>Owns the <c>account</c> schema. No other module's tables are mapped here.</summary>
public sealed class AccountManagementDbContext(DbContextOptions<AccountManagementDbContext> options) : ModuleDbContext(options)
{
    public const string SchemaName = "account";
    public const string AccountNumberSequence = "AccountNumberSequence";

    public DbSet<BankAccount> BankAccounts => Set<BankAccount>();

    public DbSet<AccountType> AccountTypes => Set<AccountType>();

    protected override string Schema => SchemaName;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // 11-digit body; the 12th digit is a Luhn check digit computed in the domain.
        modelBuilder.HasSequence<long>(AccountNumberSequence)
            .StartsAt(10_000_000_001)
            .IncrementsBy(1)
            .HasMax(99_999_999_999);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AccountManagementDbContext).Assembly);
    }
}

public sealed class AccountManagementDbContextFactory : Banking.Platform.Persistence.DesignTimeDbContextFactoryBase<AccountManagementDbContext>
{
    protected override string Schema => AccountManagementDbContext.SchemaName;

    protected override AccountManagementDbContext Create(DbContextOptions<AccountManagementDbContext> options) => new(options);
}
