namespace Banking.BuildingBlocks.Domain;

/// <summary>A fact that happened inside an aggregate. Has no dependency on a dispatching library.</summary>
public interface IDomainEvent
{
    Guid EventId { get; }

    DateTimeOffset OccurredOnUtc { get; }
}

/// <summary>Convenience base record for domain events.</summary>
public abstract record DomainEvent(DateTimeOffset OccurredOnUtc) : IDomainEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();
}

/// <summary>Implemented by aggregates so infrastructure can collect their events without knowing their types.</summary>
public interface IHasDomainEvents
{
    IReadOnlyCollection<IDomainEvent> DomainEvents { get; }

    void ClearDomainEvents();
}
