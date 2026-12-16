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

    // The operation names the library gives its spans (RabbitMQDiagnosticSource); the event is in their MessageId tag.
    private const string SendOperation = "RabbitMqClient.Send";
    private const string ProcessOperation = "RabbitMqClient.Process";

    public string ToShownText() => Match(
        request => request.Endpoint.ToShownText(),
        sent => $"send {sent.Event.ToShownText()}",
        processed => $"process {processed.Event.ToShownText()}",
        unlisted => unlisted.Shown);

    /// <summary>The span a trace shows by its operation name and, for RabbitMQ's, the event in its MessageId tag.</summary>
    public static Span Read(string operationName, string? messageId)
    {
        if (operationName == SendOperation && messageId is not null)
        {
            return new Sent(Event.Read(messageId));
        }

        if (operationName == ProcessOperation && messageId is not null)
        {
            return new Processed(Event.Read(messageId));
        }

        return Endpoint.Read(operationName) is Endpoint.Unlisted
            ? new Unlisted(operationName)
            : new Request(Endpoint.Read(operationName));
    }
}
