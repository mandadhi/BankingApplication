using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Banking.Platform.Persistence;

/// <summary>
/// Applies pending migrations for every module context, in registration order (platform contexts first).
/// Used for local development and container start-up only; production applies reviewed idempotent scripts.
/// </summary>
public sealed partial class DatabaseMigrator(IServiceProvider services, IEnumerable<MigratableContext> contexts, ILogger<DatabaseMigrator> logger)
{
    public async Task MigrateAsync(CancellationToken cancellationToken)
    {
        foreach (var context in contexts)
        {
            await using var scope = services.CreateAsyncScope();
            var db = (DbContext)scope.ServiceProvider.GetRequiredService(context.ContextType);
            LogMigrating(logger, context.ContextType.Name, context.Schema);
            await db.Database.MigrateAsync(cancellationToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Applying migrations for {Context} (schema {Schema})")]
    private static partial void LogMigrating(ILogger logger, string context, string schema);
}
