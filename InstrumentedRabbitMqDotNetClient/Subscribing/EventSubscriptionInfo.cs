using System;

namespace InstrumentedRabbitMqDotNetClient.Subscribing;

internal record EventSubscriptionInfo
{
    public required Type EventSubscriptionType { get; init; }

    public required Type EventType { get; init; }
}