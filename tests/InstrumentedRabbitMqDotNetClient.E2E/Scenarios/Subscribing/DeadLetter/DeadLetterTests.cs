using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Broker;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Containers;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Http.TestApplication;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Tracing;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Vocabulary;
using JoanComasFdz.AssertingThat;

namespace InstrumentedRabbitMqDotNetClient.E2E.Scenarios.Subscribing;

/// <summary>An event whose handler fails is rejected into the queue's dead-letter queue, instead of being acknowledged and lost.</summary>
public sealed class DeadLetterTests : BaseE2E
{
    [PlayAgainstContainers]
    [ExpectsTheTestApplicationToLog("Error executing event handler 'FailingSubscription'")]
    public async Task AnEventWhoseHandlerFailsEndsUpInTheDeadLetterQueue()
    {
        // When
        await Api.TestApplication.PublishFailing.GetAsync();

        // Then
        var response = await Api.TestApplication.PublishFailing.ReadAsync();
        Asserting.That(response).ConfirmsThePublish();

        // When
        await RabbitMq.DeadLetterQueue.WaitUntilHoldsAsync(new Event.TestFailingEvent());
        await Jaeger.Trace.WaitUntilShowsAsync(new Span.Processed(new Event.TestFailingEvent()));

        // Then
        var deadLetters = await RabbitMq.DeadLetterQueue.ReadAsync();
        var trace = await Jaeger.Trace.ReadAsync();
        var log = await Containers.TestApplication.ReadLogAsync();
        Asserting.That(deadLetters).Holds(new Event.TestFailingEvent());
        Asserting.That(trace)
            .ShowsTheChain(
                new Span.Request(new Endpoint.PublishFailing()),
                new Span.Sent(new Event.TestFailingEvent()),
                new Span.Processed(new Event.TestFailingEvent()))
            .HasOnlyFailed(new Span.Processed(new Event.TestFailingEvent()))
            .ShowsTheErrorType(new Span.Processed(new Event.TestFailingEvent()), "System.InvalidOperationException");
        Asserting.That(log).ShowsNoMessageBodies();
    }
}
