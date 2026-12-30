using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Banking.Platform.Persistence;

/// <summary>
/// Lets <c>dotnet ef</c> create a module context without starting the host. Adding migrations needs no database;
/// commands that connect (database update, script --idempotent against a live DB) read
/// <c>ConnectionStrings__BankingPlatform</c> from the environment.
/// </summary>
public abstract class DesignTimeDbContextFactoryBase<TContext> : IDesignTimeDbContextFactory<TContext>
    where TContext : DbContext
{
    private const string FallbackConnectionString =
        "Server=(localdb)\\MSSQLLocalDB;Database=BankingPlatform_Design;Trusted_Connection=True;TrustServerCertificate=True";

    protected abstract string Schema { get; }

    public TContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__BankingPlatform") ?? FallbackConnectionString;
        var builder = new DbContextOptionsBuilder<TContext>();
        builder.UseSqlServer(connectionString, sql =>
        {
            sql.MigrationsAssembly(typeof(TContext).Assembly.GetName().Name);
            sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schema);
        });
        return Create(builder.Options);
    }

    protected abstract TContext Create(DbContextOptions<TContext> options);
}
