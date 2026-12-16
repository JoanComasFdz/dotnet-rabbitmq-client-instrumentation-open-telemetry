using Dunet;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Vocabulary;

/// <summary>An event the TestApplication publishes, by its name: the routing key it travels with.</summary>
[Union]
public partial record Event
{
    partial record TestEvent;

    partial record TestEventTwo;

    partial record TestFailingEvent;

    partial record Unlisted(string Shown);

    private static readonly Event[] Listed = [new TestEvent(), new TestEventTwo(), new TestFailingEvent()];

    public string ToShownText() => Match(
        testEvent => "test.event",
        testEventTwo => "test.event.two",
        testFailingEvent => "test.event.failing",
        unlisted => unlisted.Shown);

    public static Event Read(string shown) =>
        Listed.FirstOrDefault(theEvent => theEvent.ToShownText() == shown) ?? new Unlisted(shown);
}
