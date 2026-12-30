using Banking.BuildingBlocks.Contracts;
using Banking.BuildingBlocks.Domain;

namespace Banking.BuildingBlocks.Application.Messaging;

/// <summary>
/// Owned by each module: decides which domain events become public integration events. Returning <c>null</c>
/// keeps an event private to the module. Mapping is explicit so internal domain changes never leak by accident.
/// </summary>
public interface IIntegrationEventMapper
{
    IIntegrationEvent? Map(IDomainEvent domainEvent);
}
