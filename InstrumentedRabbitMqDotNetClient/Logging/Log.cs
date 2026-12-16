using System;
using Microsoft.Extensions.Logging;

namespace InstrumentedRabbitMqDotNetClient.Logging;

/// <summary>
/// Every log entry the library writes, source-generated (no boxing, no work when the level is off). None of them
/// includes an event's content: an event can be personal or secret, and logs are kept and shown widely.
/// </summary>
internal static partial class Log
{
    // Connection
    [LoggerMessage(EventId = 1001, Level = LogLevel.Debug, Message = "Connecting to RabbitMQ...")]
    public static partial void ConnectingToRabbitMq(this ILogger logger);

    [LoggerMessage(EventId = 1002, Level = LogLevel.Information, Message = "Connected to RabbitMQ at '{Host}'.")]
    public static partial void ConnectedToRabbitMq(this ILogger logger, string host);

    [LoggerMessage(EventId = 1003, Level = LogLevel.Information, Message = "Connection to RabbitMQ failed, trying again in {IntervalInSeconds} seconds until {Until}... Error is: {ConnectionError}")]
    public static partial void ConnectionFailed(this ILogger logger, double intervalInSeconds, DateTime until, string connectionError);

    // Publishing
    [LoggerMessage(EventId = 2001, Level = LogLevel.Debug, Message = "Published event {EventName} to exchange {ExchangeName} with RootActivityId {RootActivityId}, ActivityId {ActivityId}, ActivityParentId {ActivityParentId}.")]
    public static partial void Published(this ILogger logger, string eventName, string exchangeName, string? rootActivityId, string? activityId, string? activityParentId);

    [LoggerMessage(EventId = 2002, Level = LogLevel.Error, Message = "Error when publishing event {EventName} to exchange {ExchangeName}.")]
    public static partial void PublishFailed(this ILogger logger, Exception exception, string eventName, string exchangeName);

    // Subscribing
    [LoggerMessage(EventId = 3001, Level = LogLevel.Debug, Message = "Configuring consumer...")]
    public static partial void ConfiguringConsumer(this ILogger logger);

    [LoggerMessage(EventId = 3002, Level = LogLevel.Debug, Message = "Consumer configured queue '{QueueName}'.")]
    public static partial void ConsumerConfigured(this ILogger logger, string queueName);

    [LoggerMessage(EventId = 3003, Level = LogLevel.Debug, Message = "Binding queue '{QueueName}' on exchange '{Exchange}' to event '{EventName}'...")]
    public static partial void BindingQueue(this ILogger logger, string queueName, string exchange, string eventName);

    // The end-to-end tests wait for this text to know the app is ready.
    [LoggerMessage(EventId = 3004, Level = LogLevel.Information, Message = "All event subscriptions bound!")]
    public static partial void AllSubscriptionsBound(this ILogger logger);

    [LoggerMessage(EventId = 3005, Level = LogLevel.Debug, Message = "Received {EventName} with Operation Id {RequestId}. Processing...")]
    public static partial void Received(this ILogger logger, string eventName, string requestId);

    [LoggerMessage(EventId = 3006, Level = LogLevel.Debug, Message = "Finished processing {EventName} on Operation Id {OperationId}.")]
    public static partial void FinishedProcessing(this ILogger logger, string eventName, string operationId);

    [LoggerMessage(EventId = 3007, Level = LogLevel.Error, Message = "Error executing event handler '{Handler}' for event {EventName}; the message goes to the dead-letter queue.")]
    public static partial void HandlerFailed(this ILogger logger, Exception exception, string? handler, string eventName);

    [LoggerMessage(EventId = 3008, Level = LogLevel.Critical, Message = "Unable to instantiate an event subscription for event {EventName}. Check that every type its constructor takes is registered in the service collection.")]
    public static partial void SubscriptionNotCreated(this ILogger logger, string eventName);

    [LoggerMessage(EventId = 3009, Level = LogLevel.Information, Message = "InstrumentedRabbitMqDotNetClient is disposing...")]
    public static partial void Disposing(this ILogger logger);

    [LoggerMessage(EventId = 3010, Level = LogLevel.Information, Message = "InstrumentedRabbitMqDotNetClient is disposed.")]
    public static partial void Disposed(this ILogger logger);

    private static readonly Func<ILogger, string, IDisposable?> RequestScope =
        LoggerMessage.DefineScope<string>("{RequestId}");

    /// <summary>A scope that adds the request's (the trace's) ID to every entry logged while handling a message.</summary>
    public static IDisposable? BeginRequestScope(this ILogger logger, string requestId) => RequestScope(logger, requestId);
}
