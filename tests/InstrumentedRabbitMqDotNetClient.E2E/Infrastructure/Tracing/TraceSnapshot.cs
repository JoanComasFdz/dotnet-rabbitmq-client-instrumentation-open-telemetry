using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Vocabulary;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Tracing;

/// <summary>The spans of one trace, as Jaeger shows them.</summary>
public sealed record TraceSnapshot(IReadOnlyList<SpanSnapshot> Spans)
{
    /// <summary>The spans whose parent isn't in the trace: the scenario's own client span is never exported.</summary>
    public IEnumerable<SpanSnapshot> Roots => Spans.Where(span => span.ParentId is null || Spans.All(other => other.Id != span.ParentId));

    public IEnumerable<SpanSnapshot> ChildrenOf(SpanSnapshot parent) => Spans.Where(span => span.ParentId == parent.Id);

    /// <summary>The trace as a tree, one span a line, children indented under their parent; "no spans" when empty.</summary>
    public string ToShownText()
    {
        if (Spans.Count == 0)
        {
            return "no spans";
        }

        var lines = new List<string>();
        foreach (var root in Roots)
        {
            AddLines(root, 0);
        }

        return Environment.NewLine + string.Join(Environment.NewLine, lines);

        void AddLines(SpanSnapshot span, int depth)
        {
            lines.Add($"{new string(' ', depth * 2)}- {span.ToShownText()}");
            foreach (var child in ChildrenOf(span))
            {
                AddLines(child, depth + 1);
            }
        }
    }
}

/// <summary>
/// One span: what it records, the service that recorded it, whether it failed and with which error type, whether one of its tags holds a
/// message body (the events travel as JSON objects), and, for a RabbitMQ (producer or consumer) span, its messaging tags.
/// </summary>
public sealed record SpanSnapshot(
    string Id,
    string? ParentId,
    Span What,
    Service Service,
    bool Failed,
    string? ErrorType,
    bool RecordsAMessageBody,
    MessagingTags? Messaging)
{
    public string ToShownText() =>
        $"{What.ToShownText()} ({Service.ToShownText()}){(Failed ? $", failed{(ErrorType is null ? string.Empty : $" with {ErrorType}")}" : string.Empty)}{(RecordsAMessageBody ? ", records a message body" : string.Empty)}";
}
