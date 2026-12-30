using System.Reflection;
using Banking.BuildingBlocks.Contracts;
using Banking.BuildingBlocks.Infrastructure.Outbox;
using Banking.Platform.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Platform.Tests;

public sealed record SampleIntegrationEvent(Guid EventId, DateTimeOffset OccurredOnUtc, string Payload) : IntegrationEvent(EventId, OccurredOnUtc);

public sealed class RecordingHandler : IIntegrationEventHandler<SampleIntegrationEvent>
{
    public List<SampleIntegrationEvent> Received { get; } = [];

    public Task HandleAsync(SampleIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        Received.Add(integrationEvent);
        return Task.CompletedTask;
    }
}

public sealed class MessagingTests
{
    [Fact]
    public async Task InMemoryEventBus_DispatchesToEveryRegisteredHandler()
    {
        var first = new RecordingHandler();
        var second = new RecordingHandler();
        var services = new ServiceCollection()
            .AddSingleton<IIntegrationEventHandler<SampleIntegrationEvent>>(first)
            .AddSingleton<IIntegrationEventHandler<SampleIntegrationEvent>>(second)
            .BuildServiceProvider();
        var bus = new InMemoryEventBus(services.GetRequiredService<IServiceScopeFactory>());
        var integrationEvent = new SampleIntegrationEvent(Guid.NewGuid(), DateTimeOffset.UtcNow, "hello");

        await bus.PublishAsync(integrationEvent, TestContext.Current.CancellationToken);

        first.Received.ShouldHaveSingleItem().ShouldBe(integrationEvent);
        second.Received.ShouldHaveSingleItem().ShouldBe(integrationEvent);
    }

    [Fact]
    public void Registry_ResolvesOnlyRegisteredIntegrationEventTypes()
    {
        var registry = new IntegrationEventTypeRegistry([new IntegrationEventAssembly(Assembly.GetExecutingAssembly())]);

        registry.Resolve(typeof(SampleIntegrationEvent).FullName!).ShouldBe(typeof(SampleIntegrationEvent));
        registry.Resolve(typeof(RecordingHandler).FullName!).ShouldBeNull();
        registry.Resolve("System.Diagnostics.Process").ShouldBeNull();
    }

    [Fact]
    public void OutboxMessage_MarkFailed_CountsAttemptsAndTruncatesError()
    {
        var message = OutboxMessage.Create(Guid.NewGuid(), "t", "{}", DateTimeOffset.UtcNow, null);

        message.MarkFailed(new string('x', OutboxMessage.MaxErrorLength + 100));
        message.MarkFailed("second");

        message.AttemptCount.ShouldBe(2);
        message.LastError.ShouldBe("second");
        message.ProcessedOnUtc.ShouldBeNull();
    }
}
