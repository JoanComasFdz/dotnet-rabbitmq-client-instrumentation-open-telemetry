using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Containers;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Broker;

/// <summary>RabbitMQ, as an operator sees it in its management UI: the TestApplication's exchange and queues.</summary>
public sealed class RabbitMq : IDisposable
{
    private readonly ManagementApi _api;

    internal RabbitMq(Components components, TraceContext trace)
    {
        _api = new ManagementApi(components.RabbitMqManagementUrl, components.RabbitMqCredentials);
        Exchange = new Exchange(_api, components.TestApplicationExchange, trace);
        DeadLetterQueue = new DeadLetterQueue(_api, components.TestApplicationDeadLetterQueue, trace);
    }

    /// <summary>The exchange the TestApplication publishes to and consumes from.</summary>
    public Exchange Exchange { get; }

    /// <summary>The TestApplication's dead-letter queue: where an event whose handler failed ends up.</summary>
    public DeadLetterQueue DeadLetterQueue { get; }

    public void Dispose() => _api.Dispose();
}
