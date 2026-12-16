using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Vocabulary;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Tracing;

/// <summary>The scenario's trace, as Jaeger shows it.</summary>
public sealed class Trace
{
    private readonly JaegerQuery _query;
    private readonly TraceContext _trace;

    internal Trace(JaegerQuery query, TraceContext trace)
    {
        _query = query;
        _trace = trace;
    }

    /// <summary>Waits until Jaeger shows the span in the scenario's trace (the app exports its spans in batches).</summary>
    public Task WaitUntilShowsAsync(Span span) =>
        Waiting.UntilAsync(
            cancellationToken => _query.ReadTraceAsync(_trace.TraceId, cancellationToken),
            trace => trace.Spans.Any(shown => shown.What == span),
            $"the trace to show \"{span.ToShownText()}\"",
            trace => trace.ToShownText());

    /// <summary>The spans Jaeger shows in the scenario's trace, now.</summary>
    public Task<TraceSnapshot> ReadAsync() =>
        _query.ReadTraceAsync(_trace.TraceId, TestContext.Current.CancellationToken);
}
