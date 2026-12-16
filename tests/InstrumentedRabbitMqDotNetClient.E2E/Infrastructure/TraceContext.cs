using System.Diagnostics;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure;

/// <summary>
/// The scenario's own trace: every request it makes carries it (W3C <c>traceparent</c>), so everything the system
/// does for the scenario lands in this one trace, apart from any other scenario's.
/// </summary>
public sealed record TraceContext(ActivityTraceId TraceId, ActivitySpanId ParentSpanId)
{
    public static TraceContext New() => new(ActivityTraceId.CreateRandom(), ActivitySpanId.CreateRandom());

    public string ToTraceparent() => $"00-{TraceId.ToHexString()}-{ParentSpanId.ToHexString()}-01";
}
