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

    /// <summary>The span failed with this error type (<c>error.type</c>: the full name of the exception's type).</summary>
    public static AssertingThat<TraceSnapshot> ShowsTheErrorType(this AssertingThat<TraceSnapshot> assertingThat, Span span, string errorType)
    {
        var trace = assertingThat.InstanceToAssert;
        var shown = trace.Spans.FirstOrDefault(candidate => candidate.What == span);
        Assert.True(
            shown?.ErrorType == errorType,
            $"The trace shows:{trace.ToShownText()}{Environment.NewLine}but \"{span.ToShownText()}\" was expected to fail with {errorType}.");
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

    /// <summary>
    /// Every RabbitMQ span is named and tagged by OpenTelemetry's semantic conventions for RabbitMQ (v1.46.0): named
    /// "{operation} {destination}", <c>messaging.system.name</c> "rabbitmq", a producer's operation "send"/"publish" to
    /// <c>{exchange}:{routing key}</c>, a consumer's "process"/"process" from <c>{exchange}:{routing key}:{queue}</c>
    /// with its delivery tag, and the server it talks to.
    /// </summary>
    public static AssertingThat<TraceSnapshot> FollowsTheMessagingConventions(this AssertingThat<TraceSnapshot> assertingThat)
    {
        var trace = assertingThat.InstanceToAssert;
        var problems = trace.Spans
            .Where(span => span.Messaging is not null)
            .SelectMany(span => ConventionProblems(span.Messaging!))
            .ToList();
        Assert.True(
            problems.Count == 0,
            $"The trace's RabbitMQ spans don't follow the messaging conventions:{Environment.NewLine}{string.Join(Environment.NewLine, problems)}");
        return assertingThat;
    }

    private static IEnumerable<string> ConventionProblems(MessagingTags span)
    {
        var producer = span.Kind == "producer";
        var (operationType, operationName, parts) = producer ? ("send", "publish", 2) : ("process", "process", 3);

        if (span.SpanName != $"{span.OperationName} {span.DestinationName}")
        {
            yield return $"- \"{span.SpanName}\" isn't named \"{{operation}} {{destination}}\" (\"{span.OperationName} {span.DestinationName}\").";
        }

        foreach (var (tag, shown, expected) in new[]
        {
            ("messaging.system.name", span.SystemName, "rabbitmq"),
            ("messaging.operation.type", span.OperationType, operationType),
            ("messaging.operation.name", span.OperationName, operationName),
        })
        {
            if (shown != expected)
            {
                yield return $"- \"{span.SpanName}\" has {tag} \"{shown}\", but \"{expected}\" was expected.";
            }
        }

        var destination = span.DestinationName?.Split(':') ?? [];
        if (destination.Length != parts || destination.Any(string.IsNullOrEmpty) || destination[1] != span.RoutingKey)
        {
            var expected = producer ? "{exchange}:{routing key}" : "{exchange}:{routing key}:{queue}";
            yield return $"- \"{span.SpanName}\" has messaging.destination.name \"{span.DestinationName}\", but {expected} with the routing key \"{span.RoutingKey}\" was expected.";
        }

        if (!producer && !ulong.TryParse(span.DeliveryTag, out _))
        {
            yield return $"- \"{span.SpanName}\" has rabbitmq.message.delivery_tag \"{span.DeliveryTag}\", but a number was expected.";
        }

        if (string.IsNullOrEmpty(span.ServerAddress) || !int.TryParse(span.ServerPort, out _))
        {
            yield return $"- \"{span.SpanName}\" has server.address \"{span.ServerAddress}\" and server.port \"{span.ServerPort}\", but the RabbitMQ server it talks to was expected.";
        }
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
