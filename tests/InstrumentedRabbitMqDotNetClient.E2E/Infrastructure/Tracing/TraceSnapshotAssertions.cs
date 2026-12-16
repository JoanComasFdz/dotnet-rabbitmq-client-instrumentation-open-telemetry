using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Vocabulary;
using JoanComasFdz.AssertingThat;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Tracing;

public static class TraceSnapshotAssertions
{
    /// <summary>
    /// The trace is exactly this chain of spans: the first is its root, and each next one is the only child of the one
    /// before it. Nothing else is in the trace.
    /// </summary>
    public static AssertingThat<TraceSnapshot> ShowsTheChain(this AssertingThat<TraceSnapshot> assertingThat, params Span[] chain)
    {
        var trace = assertingThat.InstanceToAssert;
        var expected = string.Join(" → ", chain.Select(span => span.ToShownText()));
        Assert.True(
            IsTheChain(trace, chain),
            $"The trace shows:{trace.ToShownText()}{Environment.NewLine}but the chain {expected} was expected.");
        return assertingThat;
    }

    /// <summary>Every span of the trace was recorded by the service.</summary>
    public static AssertingThat<TraceSnapshot> IsAllFrom(this AssertingThat<TraceSnapshot> assertingThat, Service service)
    {
        var trace = assertingThat.InstanceToAssert;
        Assert.True(
            trace.Spans.All(span => span.Service == service),
            $"The trace shows spans from other services:{trace.ToShownText()}{Environment.NewLine}but only {service.ToShownText()} was expected.");
        return assertingThat;
    }

    /// <summary>No span of the trace failed.</summary>
    public static AssertingThat<TraceSnapshot> HasNoFailedSpans(this AssertingThat<TraceSnapshot> assertingThat)
    {
        var trace = assertingThat.InstanceToAssert;
        Assert.True(
            trace.Spans.All(span => !span.Failed),
            $"The trace shows failed spans:{trace.ToShownText()}{Environment.NewLine}but none was expected to fail.");
        return assertingThat;
    }

    /// <summary>Exactly these spans failed: no other span of the trace did.</summary>
    public static AssertingThat<TraceSnapshot> HasOnlyFailed(this AssertingThat<TraceSnapshot> assertingThat, params Span[] failed)
    {
        var trace = assertingThat.InstanceToAssert;
        var expected = string.Join(", ", failed.Select(span => span.ToShownText()));
        var actuallyFailed = trace.Spans.Where(span => span.Failed).Select(span => span.What).ToList();
        Assert.True(
            actuallyFailed.Count == failed.Length && failed.All(actuallyFailed.Contains),
            $"The trace shows:{trace.ToShownText()}{Environment.NewLine}but only {expected} was expected to fail.");
        return assertingThat;
    }

    /// <summary>No span records a message body: an event's content stays out of the trace.</summary>
    public static AssertingThat<TraceSnapshot> RecordsNoMessageBodies(this AssertingThat<TraceSnapshot> assertingThat)
    {
        var trace = assertingThat.InstanceToAssert;
        Assert.True(
            trace.Spans.All(span => !span.RecordsAMessageBody),
            $"The trace shows spans that record a message body:{trace.ToShownText()}{Environment.NewLine}but none was expected to.");
        return assertingThat;
    }

    private static bool IsTheChain(TraceSnapshot trace, IReadOnlyList<Span> chain)
    {
        if (trace.Spans.Count != chain.Count)
        {
            return false;
        }

        var roots = trace.Roots.ToList();
        if (roots.Count != 1 || roots[0].What != chain[0])
        {
            return false;
        }

        var current = roots[0];
        foreach (var next in chain.Skip(1))
        {
            var children = trace.ChildrenOf(current).ToList();
            if (children.Count != 1 || children[0].What != next)
            {
                return false;
            }

            current = children[0];
        }

        return true;
    }
}
