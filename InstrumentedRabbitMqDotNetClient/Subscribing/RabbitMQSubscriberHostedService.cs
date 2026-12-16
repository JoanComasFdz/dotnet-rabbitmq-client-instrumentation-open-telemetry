using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using InstrumentedRabbitMqDotNetClient.Contracts;
using InstrumentedRabbitMqDotNetClient.Instrumentation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace InstrumentedRabbitMqDotNetClient.Subscribing;

internal class RabbitMQSubscriberHostedService : BackgroundService
{
    private readonly RabbitMQConfiguration _configuration;
    private readonly ILogger _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly IEventSubscriptionFactory _eventSubscriptionFactory;
    private readonly ISubscribingChannel _subscribingChannel;
    private readonly IRabbitMQDiagnosticSource _rabbitMQDiagnosticSource;

    private AsyncEventingBasicConsumer? _consumer;

    public RabbitMQSubscriberHostedService(
        RabbitMQConfiguration configuration,
        ILoggerFactory loggerFactory,
        IServiceProvider serviceProvider,
        IEventSubscriptionFactory eventSubscriptionFactory,
        ISubscribingChannel connectionManager,
        IRabbitMQDiagnosticSource rabbitMQDiagnosticSource)
    {
        _configuration = configuration;
        _logger = loggerFactory.CreateLogger<RabbitMQSubscriberHostedService>();
        _serviceProvider = serviceProvider;
        _eventSubscriptionFactory = eventSubscriptionFactory;
        _subscribingChannel = connectionManager;
        _rabbitMQDiagnosticSource = rabbitMQDiagnosticSource;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        stoppingToken.ThrowIfCancellationRequested();

        await ConfigureConsumerAsync(stoppingToken).ConfigureAwait(false);

        await AddSubscriptionsAsync(stoppingToken).ConfigureAwait(false);
    }

    private async Task ConfigureConsumerAsync(CancellationToken cancellationToken)
    {
        _logger.LogDebug("Configuring consumer...");

        _consumer = new AsyncEventingBasicConsumer(_subscribingChannel.Channel);
        _consumer.ReceivedAsync += ReceivedEventHandlerAsync;

        await _subscribingChannel.Channel
            .BasicConsumeAsync(_configuration.QueueName, autoAck: false, consumer: _consumer, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        _logger.LogDebug("Consumer configured queue '{QueueName}'.", _configuration.QueueName);
    }

    private async Task AddSubscriptionsAsync(CancellationToken cancellationToken)
    {
        foreach (var eventName in _eventSubscriptionFactory.EventNames)
        {
            _logger.LogDebug("Binding queue '{QueueName}' on exchange '{Exchange}' to event '{EventName}'...",
                _configuration.QueueName,
                _configuration.Exchange,
                eventName);
            await _subscribingChannel.Channel
                .QueueBindAsync(queue: _configuration.QueueName, exchange: _configuration.Exchange, routingKey: eventName, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        _logger.LogInformation("All event subscriptions bound!");
    }

    private async Task ReceivedEventHandlerAsync(object sender, BasicDeliverEventArgs ea)
    {
        var eventName = ea.RoutingKey;
        var activity = _rabbitMQDiagnosticSource.StartProcess(
            ea.BasicProperties,
            ea.Exchange,
            eventName,
            _configuration.QueueName,
            ea.DeliveryTag);
        var operationId = activity.TraceId.ToString();
        // The body is only valid during this handler, so it is decoded right away.
        var message = Encoding.UTF8.GetString(ea.Body.Span);
        Exception? error = null;

        _logger.LogDebug("Received {EventName} with Operation Id {RequestId}. Processing...",
            eventName,
            operationId);

        try
        {
            await HandleMessage(operationId, eventName, message).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // Already logged in HandleMessage.
            error = ex;
        }
        finally
        {
            if (error is not null)
            {
                // Not requeued: RabbitMQ moves the message to the dead-letter queue, so it is neither lost nor retried forever.
                await _subscribingChannel.Channel
                    .BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: false, ea.CancellationToken)
                    .ConfigureAwait(false);
            }
            else
            {
                await _subscribingChannel.Channel
                    .BasicAckAsync(ea.DeliveryTag, multiple: false, ea.CancellationToken)
                    .ConfigureAwait(false);
            }

            _rabbitMQDiagnosticSource.Stop(activity, error);
            _logger.LogDebug("Finished processing {EventName} on Operation Id {OperationId}.", eventName, operationId);
        }
    }

    private async Task HandleMessage(string requestId, string eventName, string content)
    {
        using var scope = _serviceProvider.CreateScope();
        using var loggerSCope = _logger.BeginScope("{@RequestId}", requestId);
        EventSubscriptionWrapper? wrapper = null;
        try
        {
            var eventType = _eventSubscriptionFactory.GetEventType(eventName);
            var parsedEvent = (IEvent?)JsonConvert.DeserializeObject(content, eventType)
                ?? throw new InvalidOperationException($"The message for {eventName} holds no event.");
            wrapper = _eventSubscriptionFactory.CreateEventBusSubscription(scope.ServiceProvider, eventName);

            await wrapper.HandleEventAsync(parsedEvent, requestId).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            // Never the message's content: an event can be personal or secret, and logs are kept and shown widely.
            _logger.LogError(
                ex,
                "Error executing event handler '{Handler}' for event {EventName}; the message goes to the dead-letter queue.",
                wrapper?.SubscriptionType.Name,
                eventName);
            throw;
        }
    }

    public override void Dispose()
    {
        _logger.LogInformation("InstrumentedRabbitMqDotNetClient is disposing...");
        if (_consumer is not null)
        {
            _consumer.ReceivedAsync -= ReceivedEventHandlerAsync;
        }

        if (_subscribingChannel.HasChannel)
        {
            _subscribingChannel.Channel.Dispose();
        }

        _logger.LogInformation("InstrumentedRabbitMqDotNetClient is disposed.");
        base.Dispose();
    }
}
