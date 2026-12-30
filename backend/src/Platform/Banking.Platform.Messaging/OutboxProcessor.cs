using System.Text.Json;
using Banking.BuildingBlocks.Contracts;
using Banking.BuildingBlocks.Infrastructure.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Banking.Platform.Messaging;

/// <summary>
/// Publishes unprocessed outbox messages of one module. Delivery is at-least-once.
/// Known limitation: designed for a single API instance. Running several instances requires row claiming
/// (UPDLOCK/READPAST) or a leader lease; see docs/03-architecture/module-communication.md.
/// </summary>
public sealed partial class OutboxProcessor<TContext>(
    IServiceScopeFactory scopeFactory,
    IntegrationEventTypeRegistry registry,
    IOptions<OutboxOptions> options,
    TimeProvider timeProvider,
    ILogger<OutboxProcessor<TContext>> logger) : BackgroundService
    where TContext : DbContext, IHasOutbox
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled)
        {
            LogDisabled(logger, typeof(TContext).Name);
            return;
        }

        using var timer = new PeriodicTimer(settings.PollingInterval, timeProvider);
        do
        {
            try
            {
                await ProcessBatchAsync(settings, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // A background worker must survive transient failures (database restart, network blip).
                LogBatchFailed(logger, ex, typeof(TContext).Name);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task<int> ProcessBatchAsync(OutboxOptions settings, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        var bus = scope.ServiceProvider.GetRequiredService<IEventBus>();

        var messages = await context.OutboxMessages
            .Where(m => m.ProcessedOnUtc == null && m.AttemptCount < settings.MaxAttempts)
            .OrderBy(m => m.OccurredOnUtc)
            .Take(settings.BatchSize)
            .ToListAsync(cancellationToken);

        foreach (var message in messages)
        {
            try
            {
                var type = registry.Resolve(message.Type)
                    ?? throw new InvalidOperationException($"Integration event type '{message.Type}' is not registered.");
                var integrationEvent = (IIntegrationEvent)(JsonSerializer.Deserialize(message.Content, type, DomainEventsToOutboxInterceptor.SerializerOptions)
                    ?? throw new InvalidOperationException("Outbox message content deserialised to null."));
                await bus.PublishAsync(integrationEvent, cancellationToken);
                message.MarkProcessed(timeProvider.GetUtcNow());
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                message.MarkFailed($"{ex.GetType().Name}: {ex.Message}");
                LogMessageFailed(logger, ex, message.Id, message.Type, message.AttemptCount);
            }
        }

        await context.SaveChangesAsync(cancellationToken);
        return messages.Count;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Outbox processing disabled for {Context}")]
    private static partial void LogDisabled(ILogger logger, string context);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox batch failed for {Context}")]
    private static partial void LogBatchFailed(ILogger logger, Exception exception, string context);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox message {MessageId} ({Type}) failed, attempt {Attempt}")]
    private static partial void LogMessageFailed(ILogger logger, Exception exception, Guid messageId, string type, int attempt);
}
