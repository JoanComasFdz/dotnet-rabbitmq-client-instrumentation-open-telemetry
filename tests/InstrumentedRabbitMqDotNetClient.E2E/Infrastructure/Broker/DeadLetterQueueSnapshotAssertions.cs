using JoanComasFdz.AssertingThat;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Vocabulary;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Broker;

public static class DeadLetterQueueSnapshotAssertions
{
    /// <summary>The dead-letter queue holds exactly these events, in this order.</summary>
    public static AssertingThat<DeadLetterQueueSnapshot> Holds(this AssertingThat<DeadLetterQueueSnapshot> assertingThat, params Event[] events)
    {
        var queue = assertingThat.InstanceToAssert;
        var expected = string.Join(", ", events.Select(theEvent => theEvent.ToShownText()));
        Assert.True(
            queue.Events.SequenceEqual(events),
            $"The dead-letter queue holds {queue.ToShownText()}, but {expected} was expected.");
        return assertingThat;
    }
}
