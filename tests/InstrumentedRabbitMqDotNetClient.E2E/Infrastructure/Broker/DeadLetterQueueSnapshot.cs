using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Vocabulary;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Broker;

/// <summary>The scenario's events in the dead-letter queue, oldest first.</summary>
public sealed record DeadLetterQueueSnapshot(IReadOnlyList<Event> Events)
{
    public string ToShownText() =>
        Events.Count == 0 ? "no events" : string.Join(", ", Events.Select(theEvent => theEvent.ToShownText()));
}
