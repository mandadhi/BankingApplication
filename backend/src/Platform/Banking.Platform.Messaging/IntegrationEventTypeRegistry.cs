using System.Reflection;
using Banking.BuildingBlocks.Contracts;

namespace Banking.Platform.Messaging;

/// <summary>
/// Allow-list of integration event types that may be deserialised from an outbox. The outbox stores a type name;
/// resolving it through this registry (instead of <c>Type.GetType</c>) prevents loading arbitrary types.
/// </summary>
public sealed class IntegrationEventTypeRegistry
{
    private readonly Dictionary<string, Type> _types = new(StringComparer.Ordinal);

    public IntegrationEventTypeRegistry(IEnumerable<IntegrationEventAssembly> assemblies)
    {
        foreach (var registration in assemblies)
        {
            RegisterFrom(registration.Assembly);
        }
    }

    public void RegisterFrom(Assembly contractsAssembly)
    {
        var eventTypes = contractsAssembly.GetExportedTypes()
            .Where(t => t is { IsAbstract: false, IsClass: true } && typeof(IIntegrationEvent).IsAssignableFrom(t));
        foreach (var type in eventTypes)
        {
            _types[type.FullName!] = type;
        }
    }

    public Type? Resolve(string typeName) => _types.GetValueOrDefault(typeName);

    public IReadOnlyCollection<Type> RegisteredTypes => _types.Values;
}
