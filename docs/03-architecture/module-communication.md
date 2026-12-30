# Module communication

Modules never call each other's handlers, repositories or `DbContext`s and never join across schemas. They
communicate through two explicit, versionable contracts, both published in the provider's `*.Contracts` project:

| Style | When | Mechanism | Consistency |
|---|---|---|---|
| **Synchronous module API** | The caller needs an answer now to make a decision (e.g. "can this account transact?") | Interface in `*.Contracts/Services`, implemented in the provider's Application, resolved from DI in the same process | Immediate, read-only |
| **Integration events** | Something happened that other modules may react to | Domain event → mapper → outbox row (same transaction) → `OutboxProcessor<T>` → `IEventBus` → `IIntegrationEventHandler<T>` | Eventual, at-least-once |

Commands across modules (one module telling another to change state) are deliberately not provided, with one
exception. A module that needs another module to act publishes an event, or the user-facing workflow calls each module's
own API.

**The exception: posting money.** `ILedgerPostingApi` (Transaction Management) posts inside the caller's open database
transaction, because a payment without its ledger entries, or the reverse, must be impossible. The caller authorizes the
operation; Transaction Management enforces status, currency, balance and limits. See
[ADR-0011](adr/0011-transaction-management-owns-the-ledger.md).

Transaction Management also offers `ITransactionModuleApi` (read-only: balance, statement, transfer allowance, counts per
branch) and publishes `TransactionCompleted`, `TransactionFailed` and `TransactionReversed` integration events.

Customer Management offers `ICustomerModuleApi` (read-only: name, KYC status, eligibility, counts) and publishes
`CustomerRegistered`, `CustomerStatusChanged` and `CustomerVerified`. For the customer dashboard and the rules on closing
a customer it reads `IAccountModuleApi.ListCustomerAccountsAsync` and `ITransactionModuleApi`; see
[Customer Management](customer-management.md).

## Synchronous contract: `IAccountModuleApi`

```csharp
// Banking.Modules.AccountManagement.Contracts.Services
public interface IAccountModuleApi
{
    Task<AccountStatusSnapshot?> GetAccountStatusAsync(Guid accountId, CancellationToken cancellationToken);
    // … and ListCustomerAccountsAsync: a customer's accounts, with masked numbers
}
public sealed record AccountStatusSnapshot(Guid AccountId, Guid CustomerId, string Status, string Currency, string BranchCode, bool CanTransact);
```

- Implemented by `AccountModuleApi` (Application, `ModuleApi/`), registered scoped.
- Returns a minimal snapshot, never the aggregate, and no account number.
- Applies **no end-user scope**: callers are trusted in-process modules, and the calling module must authorize its own
  user-facing operation first. Exposing this API over HTTP would require adding scope checks.
- **Status**: implemented; used by Transaction Management and Fund Transfer.

## Integration events (Account Management)

All derive from `IntegrationEvent(Guid EventId, DateTimeOffset OccurredOnUtc)`. Payloads carry identifiers, not
personal data, and never the account number.

| Event | Extra payload | Raised today? |
|---|---|---|
| `AccountCreatedIntegrationEvent` | AccountId, CustomerId, AccountTypeCode, Currency, BranchCode | Yes, by `POST /api/v1/accounts` |
| `AccountActivatedIntegrationEvent` | AccountId, CustomerId | Yes, when an application is approved |
| `AccountRejectedIntegrationEvent` | AccountId, CustomerId | Yes, when an application is declined |
| `AccountFrozenIntegrationEvent` | AccountId, CustomerId | Yes, when staff freeze an account |
| `AccountUnfrozenIntegrationEvent` | AccountId, CustomerId | Yes, when staff unfreeze it |
| `AccountClosedIntegrationEvent` | AccountId, CustomerId | Yes, when a closure is approved |
| `AccountClosureDeclinedIntegrationEvent` | AccountId, CustomerId | Yes, when a closure is declined |

Transfer events (reviewed, completed, failed, returned) carry an optional `Transfer` with the customer id, reference,
amount and currency. It is null in events stored before it was added.

Customer Management subscribes to these events in `CustomerNotifier` and writes one row per event to
`customer.CustomerNotifications`; the unique `SourceId` makes a repeated delivery harmless.

## Event flow

```mermaid
flowchart LR
    subgraph tx["One SQL transaction (module schema)"]
        AGG["BankAccount.Raise(AccountOpenedDomainEvent)"] --> INT["DomainEventsToOutboxInterceptor<br/>(SavingChanges)"]
        INT -- "AccountIntegrationEventMapper.Map" --> OUT[("account.OutboxMessages<br/>Type, Content (JSON), CorrelationId")]
        AGG --> TBL[("account.BankAccounts<br/>account.AccountStatusHistory")]
    end
    OUT --> OP["OutboxProcessor&lt;AccountManagementDbContext&gt;<br/>BackgroundService, PeriodicTimer"]
    OP -- "Resolve(Type) via IntegrationEventTypeRegistry" --> BUS["IEventBus = InMemoryEventBus"]
    BUS -- "new DI scope per publish" --> H1["IIntegrationEventHandler&lt;AccountCreatedIntegrationEvent&gt;<br/>(future: Notification, Customer...)"]
```

### Guarantees and rules

- **Atomicity**: the aggregate change and its outbox rows commit together, or neither does. Events are never published
  for a rolled-back change.
- **At-least-once delivery**: a row is marked processed only after every handler succeeded. A failure increments
  `AttemptCount` and records a truncated error; rows stop being retried after `Messaging:Outbox:MaxAttempts`
  (default 5) and stay in the table for investigation.
- **Handlers must be idempotent**, keyed on `EventId`, because a batch may be retried after a crash.
- **Ordering**: per module, oldest `OccurredOnUtc` first within a batch. Not guaranteed across modules or across
  retries.
- **Type allow-list**: the outbox stores a type name; `IntegrationEventTypeRegistry` resolves it only against types
  exported by contracts assemblies registered with `AddModuleOutbox<T>(contractsAssembly)`. Arbitrary type names
  cannot be instantiated.
- **Correlation**: the correlation id of the originating HTTP request is stored on each outbox row.
- **Isolation**: each publish runs in a fresh DI scope; a consumer module uses its own `DbContext`, so it cannot
  enlist in the producer's transaction.

## Known limitations and planned evolution

| Limitation | Impact | Planned change |
|---|---|---|
| `OutboxProcessor<T>` assumes a **single API instance** | Two instances may publish the same message twice (still at-least-once, but more duplicates) and race on `MarkProcessed` | Claim rows with `UPDLOCK, READPAST` in a transaction, or a leader lease; or move publication to a dedicated worker |
| **In-memory bus only** | Events reach only handlers in the same process; no cross-process consumers | Swap `IEventBus` for a broker adapter (e.g. Azure Service Bus or RabbitMQ) without changing producers or handlers ([ADR-0004](adr/0004-transactional-outbox-in-memory-bus.md)) |
| No inbox / de-duplication table | Each handler must implement idempotency itself | Add a per-module inbox keyed on `EventId` when the first consumer arrives |
| No dead-letter tooling | Rows over `MaxAttempts` need manual SQL to inspect and replay | Admin endpoint or runbook |
| Polling | Up to `PollingInterval` (5 s) publication delay | Acceptable for current use cases |

## Adding a module

Communication-specific steps when adding a module (the full checklist is in
[modular-monolith-design.md](modular-monolith-design.md#adding-a-module)):

1. Put every type other modules may use in the new module's `*.Contracts` project; reference only
   `BuildingBlocks.Contracts` from it.
2. Register the module's outbox with `services.AddModuleOutbox<TContext>(typeof(SomeIntegrationEvent).Assembly)` and
   add `DomainEventsToOutboxInterceptor` with the module's `IIntegrationEventMapper` to its `DbContext` options.
3. To consume another module's events, implement `IIntegrationEventHandler<TEvent>` in the consumer's Application or
   Infrastructure layer, register it in the consumer's `IModule.Register`, and make it idempotent.
4. To ask another module a question synchronously, reference its `*.Contracts` project and inject its module API.
   The architecture test `Modules_ReferenceOtherModules_OnlyThroughContracts` rejects any other reference.
