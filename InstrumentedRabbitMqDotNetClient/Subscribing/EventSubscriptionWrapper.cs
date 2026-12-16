using System;
using System.Reflection;
using System.Threading.Tasks;
using InstrumentedRabbitMqDotNetClient.Contracts;

namespace InstrumentedRabbitMqDotNetClient.Subscribing;

internal sealed class EventSubscriptionWrapper : IEventSubscription<IEvent>
{
    private readonly object _subscriptionInstance;

    public EventSubscriptionWrapper(Type subscriptionType, object subscriptionInstance)
    {
        SubscriptionType = subscriptionType;
        _subscriptionInstance = subscriptionInstance;
    }

    public Type SubscriptionType { get; private set; }

    public Task HandleEventAsync(IEvent receivedEvent, string operationId)
    {
        // DoNotWrapExceptions: a handler that throws before its first await throws its own exception, not a
        // TargetInvocationException, so the log and the span's error.type name what actually failed.
        var handleEventAsync = _subscriptionInstance.GetType().GetMethod(nameof(HandleEventAsync))
            ?? throw new InvalidOperationException($"{SubscriptionType.Name} has no {nameof(HandleEventAsync)} method.");
        return (Task)handleEventAsync.Invoke(_subscriptionInstance, BindingFlags.DoNotWrapExceptions, binder: null, new object[] { receivedEvent, operationId }, culture: null)!;
    }
}