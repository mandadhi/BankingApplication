namespace Banking.Platform.Messaging;

/// <summary>Bound from the <c>Messaging:Outbox</c> configuration section.</summary>
public sealed class OutboxOptions
{
    public const string SectionName = "Messaging:Outbox";

    public bool Enabled { get; set; } = true;

    public TimeSpan PollingInterval { get; set; } = TimeSpan.FromSeconds(5);

    public int BatchSize { get; set; } = 20;

    /// <summary>After this many failed attempts a message is parked and needs operator attention.</summary>
    public int MaxAttempts { get; set; } = 5;
}
