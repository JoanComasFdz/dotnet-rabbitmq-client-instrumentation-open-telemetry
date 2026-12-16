using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Vocabulary;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Broker;

/// <summary>The TestApplication's exchange.</summary>
public sealed class Exchange
{
    // What the TestApplication's events carry: their properties are all computed, so an empty object is a whole event.
    private const string Body = "{}";

    private readonly ManagementApi _api;
    private readonly string _name;
    private readonly TraceContext _trace;

    internal Exchange(ManagementApi api, string name, TraceContext trace)
    {
        _api = api;
        _name = name;
        _trace = trace;
    }

    /// <summary>Publishes the event, persistent, with the scenario's trace; fails if no queue is bound for it.</summary>
    public Task PublishAsync(Event theEvent) =>
        _api.PublishAsync(_name, theEvent.ToShownText(), Body, _trace, TestContext.Current.CancellationToken);
}
