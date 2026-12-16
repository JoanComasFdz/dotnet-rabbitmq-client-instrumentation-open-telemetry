using InstrumentedRabbitMqDotNetClient.Contracts;

namespace InstrumentedRabbitMqDotNetClient.TestApplication
{
    /// <summary>An event whose handler always fails, to show where such an event ends up: the dead-letter queue.</summary>
    public record TestFailingEvent : IEvent
    {
        public string EventName => "test.event.failing";
    }
}
