namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Tracing;

/// <summary>Jaeger, the tracing backend, as someone reading the scenario's trace in it sees it.</summary>
public sealed class Jaeger : IDisposable
{
    private readonly JaegerQuery _query;

    public Jaeger(Uri jaegerUrl, TraceContext trace)
    {
        _query = new JaegerQuery(jaegerUrl);
        Trace = new Trace(_query, trace);
    }

    /// <summary>The scenario's trace: everything the system did for the scenario's requests.</summary>
    public Trace Trace { get; }

    public void Dispose() => _query.Dispose();
}
