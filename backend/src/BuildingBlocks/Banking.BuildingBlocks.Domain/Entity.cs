namespace Banking.BuildingBlocks.Domain;

/// <summary>Base type for entities with identity equality.</summary>
public abstract class Entity<TId>
    where TId : notnull
{
    protected Entity(TId id) => Id = id;

    // Required by ORM materialisation; keeps the domain free of EF attributes.
    protected Entity() => Id = default!;

    public TId Id { get; protected set; }

    public override bool Equals(object? obj) =>
        obj is Entity<TId> other && other.GetType() == GetType() && EqualityComparer<TId>.Default.Equals(Id, other.Id);

    public override int GetHashCode() => HashCode.Combine(GetType(), Id);
}
