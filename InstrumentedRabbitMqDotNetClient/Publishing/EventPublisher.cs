using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using InstrumentedRabbitMqDotNetClient.Connection;
using InstrumentedRabbitMqDotNetClient.Contracts;
using InstrumentedRabbitMqDotNetClient.Instrumentation;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using RabbitMQ.Client;

namespace InstrumentedRabbitMqDotNetClient.Publishing
{
    internal class EventPublisher : IEventPublisher
    {
        private readonly RabbitMQConfiguration _configuration;
        private readonly IPublishingChannel _publishingChannel;
        private readonly ILogger<EventPublisher> _logger;
        private readonly IRabbitMQDiagnosticSource _rabbitMQDiagnosticSource;

        public EventPublisher(
            ILoggerFactory loggerFactory,
            RabbitMQConfiguration configuration,
            IPublishingChannel channelProvider,
            IRabbitMQDiagnosticSource rabbitMQDiagnosticSource)
        {
            _configuration = configuration;
            _publishingChannel = channelProvider;
            _rabbitMQDiagnosticSource = rabbitMQDiagnosticSource;
            _logger = loggerFactory.CreateLogger<EventPublisher>();
        }

        public Task PublishAsync(IEvent theEvent, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(theEvent);

            var payload = GetPayload(theEvent);

            return PublishEventAsync(theEvent, payload, cancellationToken);
        }

        [Obsolete("RabbitMQ.Client is fully asynchronous since version 7. Use PublishAsync instead.")]
        public void Publish(IEvent theEvent)
        {
            PublishAsync(theEvent).GetAwaiter().GetResult();
        }

        private static string GetPayload(IEvent theEvent)
        {
            var payload = JsonConvert.SerializeObject(theEvent, new JsonSerializerSettings
            {
                NullValueHandling = NullValueHandling.Ignore
            });
            return payload;
        }

        private async Task PublishEventAsync(IEvent theEvent, string payload, CancellationToken cancellationToken)
        {
            // A new instance per message, so headers (trace context) of a previous publish never leak into the next one.
            // Persistent: a message waiting in a durable queue survives a restart of RabbitMQ.
            var basicProperties = new BasicProperties { Persistent = true };
            var activity = _rabbitMQDiagnosticSource.StartSend(basicProperties, _configuration.Exchange, theEvent.EventName);
            Exception error = null;

            try
            {
                await _publishingChannel
                    .Channel
                    .BasicPublishAsync(
                        _configuration.Exchange,
                        theEvent.EventName,
                        mandatory: false,
                        basicProperties: basicProperties,
                        body: Encoding.UTF8.GetBytes(payload),
                        cancellationToken: cancellationToken)
                    .ConfigureAwait(false);

                _logger.LogDebug(
                    "Published event {@PublishedEvent} to exchange {ExchangeName} with RootActivityId {RootActivityId}, ActivityId {ActivityId}, ActivityParentId {ActivityParentId}.",
                    payload,
                    _configuration.Exchange,
                    activity.RootId,
                    activity.Id,
                    activity.ParentId);
            }
            catch (Exception ex)
            {
                _logger.LogError("Error when publishing event {eventName} with payload {eventPayload}: {@exception}", theEvent.EventName, payload, ex);
                error = ex;
                throw;
            }
            finally
            {
                _rabbitMQDiagnosticSource.Stop(activity, error);
            }
        }
    }
}