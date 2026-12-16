using InstrumentedRabbitMqDotNetClient.Contracts;

namespace InstrumentedRabbitMqDotNetClient.TestApplication
{
    public class FailingSubscription : IEventSubscription<TestFailingEvent>
    {
        public Task HandleEventAsync(TestFailingEvent receivedEvent, string operationId)
        {
            throw new InvalidOperationException($"FailingSubscription always fails, here on {receivedEvent.EventName}.");
        }
    }
}
