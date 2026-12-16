using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Containers;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Http.TestApplication;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Tracing;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Vocabulary;
using JoanComasFdz.AssertingThat;

namespace InstrumentedRabbitMqDotNetClient.E2E.Scenarios.Publishing;

/// <summary>"GET /publish": the TestApplication publishes "test.event"; its subscription publishes "test.event.two".</summary>
public sealed class PublishTests : BaseE2E
{
    [PlayAgainstContainers]
    public async Task PublishingAnEventTracesTheRequestBothEventsAndTheirHandlersInOneTrace()
    {
        // When
        await Api.TestApplication.Publish.GetAsync();

        // Then
        var response = await Api.TestApplication.Publish.ReadAsync();
        Asserting.That(response).ConfirmsThePublish();

        // When
        // The last span to end: Test2Subscription handles "test.event.two" after TestSubscription published it.
        await Jaeger.Trace.WaitUntilShowsAsync(new Span.Processed(new Event.TestEventTwo()));

        // Then
        var trace = await Jaeger.Trace.ReadAsync();
        var log = await Containers.TestApplication.ReadLogAsync();
        // The trace context travels in the messages' headers: each process span is the child of the send before it.
        Asserting.That(trace)
            .ShowsTheChain(
                new Span.Request(new Endpoint.Publish()),
                new Span.Sent(new Event.TestEvent()),
                new Span.Processed(new Event.TestEvent()),
                new Span.Sent(new Event.TestEventTwo()),
                new Span.Processed(new Event.TestEventTwo()))
            .IsAllFrom(new Service.TestApplication())
            .HasNoFailedSpans()
            .RecordsNoMessageBodies()
            .FollowsTheMessagingConventions();
        Asserting.That(log).ShowsNoMessageBodies();
    }
}
