# ADR-0004: Transactional outbox per module with an in-process event bus

- Status: Accepted
- Date: 2026-12-15

## Context

Modules must react to each other's state changes. For example, Fund Transfer must stop using an account once it is frozen or closed. Publishing an event directly after `SaveChanges` risks a dual-write failure: the data is committed but the event is lost, or the reverse. A message broker is not yet justified for a single deployable.

## Decision

- Aggregates raise **domain events** (`AggregateRoot.Raise`).
- Each module has an `IIntegrationEventMapper` (e.g. `AccountIntegrationEventMapper`) that translates domain events into **integration events** defined in its `Contracts` project. Integration events carry no full account numbers or unnecessary personal data.
- `DomainEventsToOutboxInterceptor` (a `SaveChanges` interceptor) serialises the mapped integration events into the module's own `OutboxMessages` table **in the same transaction** as the business change.
- `OutboxProcessor<TContext>`, a `BackgroundService` for each module, polls unprocessed rows (`Messaging:Outbox` options: polling interval, batch size, max attempts). A filtered index `IX_OutboxMessages_Unprocessed` supports the poll. The processor resolves the type through the `IntegrationEventTypeRegistry` **allow-list**: only types from registered Contracts assemblies can be deserialised. It then publishes through `IEventBus` and marks the row processed, or records the failure, truncated to 2000 characters, and the attempt count.
- `InMemoryEventBus` dispatches to `IIntegrationEventHandler<T>` implementations in a new DI scope per publish.
- Delivery is **at-least-once**. Handlers must be idempotent.

## Alternatives considered

| Option | Why rejected |
|---|---|
| Publish after `SaveChanges` | Dual-write problem: events can be lost on a crash between the two steps. |
| Message broker now (RabbitMQ, Azure Service Bus) | Infrastructure and operational cost before any consumer exists. The outbox keeps that path open. |
| Shared outbox table for all modules | Breaks schema ownership (ADR-0002). |
| Library (MassTransit, Wolverine, CAP) | Licensing and footprint review needed; MassTransit v9 is commercial. Can be revisited. |

## Consequences

Positive
- An event exists only if the business change committed, and vice versa.
- The event type allow-list prevents deserialising arbitrary types from the database.
- Swapping `InMemoryEventBus` for a broker publisher changes one registration.

Negative
- **Single-instance limitation**: the processor does not claim rows (no `UPDLOCK/READPAST`, no lease). Two API instances may publish the same message twice. At-least-once semantics tolerate this, but it is wasteful.
- Events published in memory are lost if the process stops after publishing but before marking the row. Redelivery happens, so handlers must be idempotent.
- Rows that hit `MaxAttempts` stay unprocessed and need operational attention. No dead-letter tooling or alerting exists yet.
- There is no outbox cleanup or retention job yet.

## Follow-ups and revisit triggers

Before running more than one instance:
- add row claiming or leader election;
- add dead-letter monitoring and an outbox retention job.

Move to a broker (and inbox de-duplication) when a module is extracted or external consumers appear.
