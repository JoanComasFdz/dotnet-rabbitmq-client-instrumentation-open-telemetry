using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Tracing;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Vocabulary;
using JoanComasFdz.AssertingThat;

namespace InstrumentedRabbitMqDotNetClient.E2E.Scenarios.Subscribing;

/// <summary>The app's queue outlives the app: an event published while it is down waits for it.</summary>
public sealed class RestartTests : BaseE2E
{
    [PlayAgainstContainers]
    public async Task AnEventPublishedWhileTheAppIsStoppedIsProcessedWhenItStartsAgain()
    {
        // Given
        await Containers.TestApplication.StopAsync();

        // When
        await RabbitMq.Exchange.PublishAsync(new Event.TestEvent());
        await Containers.TestApplication.StartAsync();
        await Jaeger.Trace.WaitUntilShowsAsync(new Span.Processed(new Event.TestEventTwo()));

        // Then
        var trace = await Jaeger.Trace.ReadAsync();
        // Published straight to RabbitMQ: the trace starts at the app processing it, the child of the scenario's own span.
        Asserting.That(trace)
            .ShowsTheChain(
                new Span.Processed(new Event.TestEvent()),
                new Span.Sent(new Event.TestEventTwo()),
                new Span.Processed(new Event.TestEventTwo()))
            .HasNoFailedSpans();
    }
}
