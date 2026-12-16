using Dunet;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Vocabulary;

/// <summary>What a span of a trace records: a request the API served, or an event sent to or processed from RabbitMQ.</summary>
[Union]
public partial record Span
{
    partial record Request(Endpoint Endpoint);

    partial record Sent(Event Event);

    partial record Processed(Event Event);

    partial record Unlisted(string Shown);


    public string ToShownText() => Match(
        request => request.Endpoint.ToShownText(),
        sent => $"send {sent.Event.ToShownText()}",
        processed => $"process {processed.Event.ToShownText()}",
        unlisted => unlisted.Shown);

    /// <summary>
    /// The span a trace shows: a producer span is an event sent and a consumer span an event processed, the event read
    /// from its routing key; any other span is a request by its operation name. Whether RabbitMQ's spans are named and
    /// tagged by OpenTelemetry's conventions is <see cref="Tracing.MessagingTags"/>'s to tell.
    /// </summary>
    public static Span Read(string operationName, string? kind, string? routingKey)
    {
        if (kind == "producer" && routingKey is not null)
        {
            return new Sent(Event.Read(routingKey));
        }

        if (kind == "consumer" && routingKey is not null)
        {
            return new Processed(Event.Read(routingKey));
        }

        return Endpoint.Read(operationName) is Endpoint.Unlisted
            ? new Unlisted(operationName)
            : new Request(Endpoint.Read(operationName));
    }
}
