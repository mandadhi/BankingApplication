using System.Text.Json;
using Banking.BuildingBlocks.Application.Auditing;
using Banking.BuildingBlocks.Application.Messaging;
using Banking.BuildingBlocks.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Banking.BuildingBlocks.Infrastructure.Outbox;

/// <summary>
/// Before SaveChanges, collects domain events from tracked aggregates, maps them to integration events with the
/// module's mapper and adds them as outbox rows to the same unit of work. One instance per module DbContext.
/// </summary>
public sealed class DomainEventsToOutboxInterceptor(IIntegrationEventMapper mapper, ICorrelationContext correlation)
    : SaveChangesInterceptor
{
    public static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        AddOutboxMessages(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        AddOutboxMessages(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void AddOutboxMessages(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var aggregates = context.ChangeTracker.Entries<IHasDomainEvents>()
            .Select(e => e.Entity)
            .Where(a => a.DomainEvents.Count > 0)
            .ToList();

        foreach (var aggregate in aggregates)
        {
            foreach (var domainEvent in aggregate.DomainEvents)
            {
                var integrationEvent = mapper.Map(domainEvent);
                if (integrationEvent is null)
                {
                    continue;
                }

                var eventType = integrationEvent.GetType();
                context.Set<OutboxMessage>().Add(OutboxMessage.Create(
                    integrationEvent.EventId,
                    eventType.FullName!,
                    JsonSerializer.Serialize(integrationEvent, eventType, SerializerOptions),
                    integrationEvent.OccurredOnUtc,
                    correlation.CorrelationId));
            }

            aggregate.ClearDomainEvents();
        }
    }
}
