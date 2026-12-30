using Microsoft.EntityFrameworkCore;

namespace Banking.BuildingBlocks.Infrastructure.Outbox;

/// <summary>Implemented by module DbContexts that own an outbox table.</summary>
public interface IHasOutbox
{
    DbSet<OutboxMessage> OutboxMessages { get; }
}
