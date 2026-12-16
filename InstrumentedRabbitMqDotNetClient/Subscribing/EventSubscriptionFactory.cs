using System;
using System.Collections.Generic;
using System.Linq;
using InstrumentedRabbitMqDotNetClient.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace InstrumentedRabbitMqDotNetClient.Subscribing;

internal class EventSubscriptionFactory : IEventSubscriptionFactory
{
    private readonly Dictionary<string, EventSubscriptionInfo> _subscriptionTypesByEventName;
    private readonly ILogger<EventSubscriptionFactory> _logger;

    public IEnumerable<string> EventNames => _subscriptionTypesByEventName.Keys;

    public EventSubscriptionFactory(ILoggerFactory loggerFactory)
    {
        _logger = loggerFactory.CreateLogger<EventSubscriptionFactory>();
        _subscriptionTypesByEventName = new Dictionary<string, EventSubscriptionInfo>();

        var typesToRegister = EventSubscriptionSearcher.GetEventSubscriptionTypes();
        SaveTypesAsSubscriptions(typesToRegister);
    }

    private void SaveTypesAsSubscriptions(IEnumerable<Type> typesToRegister)
    {
        foreach (var subscriptionType in typesToRegister)
        {
            var eventSubscriptionInterfaceType = subscriptionType.GetInterface(typeof(IEventSubscription<>).Name)
                ?? throw new InvalidOperationException($"{subscriptionType.Name} doesn't implement {typeof(IEventSubscription<>).Name}.");
            var eventType = eventSubscriptionInterfaceType.GetGenericArguments().First();
            var eventName = CreateEvent(eventType).EventName;

            _subscriptionTypesByEventName.Add(eventName, new EventSubscriptionInfo {EventSubscriptionType = subscriptionType, EventType = eventType});
        }
    }

    /// <summary>An instance of the event type, to read its name: the routing key it is bound with.</summary>
    private static IEvent CreateEvent(Type eventType)
    {
        try
        {
            return (IEvent)Activator.CreateInstance(eventType)!;
        }
        catch (MissingMethodException e)
        {
            throw new InvalidOperationException(
                $"The event {eventType.Name} needs a public parameterless constructor: it is created to read its {nameof(IEvent.EventName)}.", e);
        }
    }

    public EventSubscriptionWrapper CreateEventBusSubscription(IServiceProvider serviceProvider, string eventName)
    {
        try
        {
            var subscriptionInfo = _subscriptionTypesByEventName[eventName];
            var subscriptionInstance = serviceProvider.GetRequiredService(subscriptionInfo.EventSubscriptionType);

            return new EventSubscriptionWrapper(subscriptionInfo.EventSubscriptionType, subscriptionInstance);
        }
        catch (Exception)
        {
            _logger.LogCritical("Unable to instantiate an event subscription for event {eventName}. Check if there is a type being injected in the constructor which is not properly registered in the Startup.ConfigureServices() method.", eventName);
            throw;
        }
    }

    public Type GetEventType(string eventName)
    {
        return _subscriptionTypesByEventName[eventName].EventType;
    }
}