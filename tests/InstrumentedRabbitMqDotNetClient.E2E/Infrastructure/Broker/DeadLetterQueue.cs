using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Vocabulary;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Broker;

/// <summary>The TestApplication's dead-letter queue, showing only the scenario's messages.</summary>
public sealed class DeadLetterQueue
{
    private readonly ManagementApi _api;
    private readonly string _name;
    private readonly TraceContext _trace;

    internal DeadLetterQueue(ManagementApi api, string name, TraceContext trace)
    {
        _api = api;
        _name = name;
        _trace = trace;
    }

    /// <summary>Waits until the queue holds the event.</summary>
    public Task WaitUntilHoldsAsync(Event theEvent) =>
        Waiting.UntilAsync(
            ReadAsync,
            queue => queue.Events.Contains(theEvent),
            $"the dead-letter queue to hold \"{theEvent.ToShownText()}\"",
            queue => queue.ToShownText());

    /// <summary>The scenario's events in the queue, now; they stay in it.</summary>
    public Task<DeadLetterQueueSnapshot> ReadAsync() => ReadAsync(TestContext.Current.CancellationToken);

    private async Task<DeadLetterQueueSnapshot> ReadAsync(CancellationToken cancellationToken)
    {
        var routingKeys = await _api.PeekRoutingKeysAsync(_name, _trace, cancellationToken);
        return new DeadLetterQueueSnapshot(routingKeys.Select(Event.Read).ToList());
    }
}
