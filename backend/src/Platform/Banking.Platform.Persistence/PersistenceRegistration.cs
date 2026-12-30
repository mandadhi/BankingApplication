using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Banking.Platform.Persistence;

public static class PersistenceRegistration
{
    public const string ReadinessTag = "ready";

    /// <summary>
    /// Registers a module-owned DbContext against the shared SQL Server database. The context's migrations live in
    /// the context's own assembly and its migration history table lives in its own schema, so a module's migrations
    /// can only ever see and change its own schema.
    /// </summary>
    public static IServiceCollection AddModuleDbContext<TContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        string schema,
        Action<IServiceProvider, DbContextOptionsBuilder>? configure = null)
        where TContext : DbContext
    {
        var options = configuration.GetSection(DatabaseOptions.SectionName).Get<DatabaseOptions>() ?? new DatabaseOptions();
        var connectionString = configuration.GetConnectionString(options.ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Connection string '{options.ConnectionStringName}' is not configured. Set it with user secrets " +
                $"(dotnet user-secrets set \"ConnectionStrings:{options.ConnectionStringName}\" \"...\") or the " +
                $"environment variable ConnectionStrings__{options.ConnectionStringName}.");
        }

        services.AddDbContext<TContext>((sp, builder) =>
        {
            builder.UseSqlServer(connectionString, sql =>
            {
                sql.MigrationsAssembly(typeof(TContext).Assembly.GetName().Name);
                sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, schema);
                sql.CommandTimeout(options.CommandTimeoutSeconds);
                sql.EnableRetryOnFailure(options.MaxRetryCount);
            });
            configure?.Invoke(sp, builder);
        });

        services.AddSingleton(new MigratableContext(typeof(TContext), schema));
        services.AddHealthChecks().AddDbContextCheck<TContext>(
            name: $"database-{schema}",
            failureStatus: HealthStatus.Unhealthy,
            tags: [ReadinessTag]);
        return services;
    }
}

/// <summary>Records a DbContext that owns migrations, in registration order.</summary>
public sealed record MigratableContext(Type ContextType, string Schema);

internal static class HistoryRepository
{
    public const string DefaultTableName = "__EFMigrationsHistory";
}
