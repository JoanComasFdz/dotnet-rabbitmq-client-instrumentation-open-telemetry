using System;

namespace InstrumentedRabbitMqDotNetClient.Subscribing;

internal sealed record EventSubscriptionInfo
{
    public required Type EventSubscriptionType { get; init; }

    public required Type EventType { get; init; }
}