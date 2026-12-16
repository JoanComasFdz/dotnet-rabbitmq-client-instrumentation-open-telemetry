using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using OpenTelemetry;
using OpenTelemetry.Context.Propagation;
using RabbitMQ.Client;

namespace InstrumentedRabbitMqDotNetClient.Instrumentation
{
    /// <summary>
    /// <para>
    /// Creates the spans of publishing and processing a message, named and tagged by OpenTelemetry's semantic conventions
    /// for RabbitMQ (https://opentelemetry.io/docs/specs/semconv/messaging/rabbitmq/, v1.46.0), and carries the trace
    /// context in the message's headers (W3C <c>traceparent</c>), so a consumer's span is the child of the publisher's.
    /// </para>
    /// </summary>
    internal sealed class RabbitMQDiagnosticSource : IRabbitMQDiagnosticSource
    {
        public const string RabbitMQDiagnosticSourceName = "RabbitMqClient";

        // The port the ConnectionFactory connects to: AddRabbitMQ sets only the host name.
        private const int AmqpPort = 5672;

        private static readonly ActivitySource ActivitySource = new(RabbitMQDiagnosticSourceName);
        private static readonly TextMapPropagator Propagator = Propagators.DefaultTextMapPropagator;

        private static readonly Activity NoActivity = new("");

        private readonly string _serverAddress;

        public RabbitMQDiagnosticSource(RabbitMQConfiguration configuration)
        {
            _serverAddress = configuration.Host;
        }

        public Activity StartSend(IBasicProperties props, string exchange, string routingKey)
        {
            const string operationName = "publish";
            var destination = DestinationName(exchange, routingKey);
            var activity = ActivitySource.StartActivity($"{operationName} {destination}", ActivityKind.Producer);
            if (activity is null)
            {
                return NoActivity;
            }

            AddMessagingTags(activity, "send", operationName, destination, routingKey);
            Propagator.Inject(new PropagationContext(activity.Context, Baggage.Current), props, InjectContextIntoHeader);
            return activity;
        }

        public Activity StartProcess(IReadOnlyBasicProperties props, string exchange, string routingKey, string queue, ulong deliveryTag)
        {
            const string operationName = "process";
            var parentContext = Propagator.Extract(default, props, ExtractTraceContextFromBasicProperties);
            Baggage.Current = parentContext.Baggage;

            var destination = DestinationName(exchange, routingKey, queue);
            var activity = ActivitySource.StartActivity($"{operationName} {destination}", ActivityKind.Consumer, parentContext.ActivityContext);
            if (activity is null)
            {
                return NoActivity;
            }

            AddMessagingTags(activity, "process", operationName, destination, routingKey);
            activity.SetTag("rabbitmq.message.delivery_tag", (long)deliveryTag);
            return activity;
        }

        public void Stop(Activity activity, Exception? error = null)
        {
            if (activity == NoActivity)
            {
                return;
            }

            if (error is null)
            {
                activity.SetStatus(ActivityStatusCode.Ok);
            }
            else
            {
                // Only the type: an exception's message can carry the event's content.
                activity.SetTag("error.type", error.GetType().FullName);
                activity.SetStatus(ActivityStatusCode.Error);
            }

            activity.Stop();
        }

        private void AddMessagingTags(Activity activity, string operationType, string operationName, string destination, string routingKey)
        {
            activity.SetTag("messaging.system.name", "rabbitmq");
            activity.SetTag("messaging.operation.type", operationType);
            activity.SetTag("messaging.operation.name", operationName);
            activity.SetTag("messaging.destination.name", destination);
            if (!string.IsNullOrEmpty(routingKey))
            {
                activity.SetTag("rabbitmq.destination.routing_key", routingKey);
            }

            activity.SetTag("server.address", _serverAddress);
            activity.SetTag("server.port", AmqpPort);
        }

        /// <summary>
        /// <c>{exchange}:{routing key}</c> when publishing, <c>{exchange}:{routing key}:{queue}</c> when processing: each
        /// part only when not empty, the queue only when it isn't the routing key, and <c>amq.default</c> when nothing is
        /// left (the default exchange, no routing key).
        /// </summary>
        private static string DestinationName(string exchange, string routingKey, string? queue = null)
        {
            var parts = new[] { exchange, routingKey, queue == routingKey ? null : queue }
                .Where(part => !string.IsNullOrEmpty(part))
                .ToArray();
            return parts.Length == 0 ? "amq.default" : string.Join(":", parts);
        }

        private static void InjectContextIntoHeader(IBasicProperties props, string key, string value)
        {
            props.Headers ??= new Dictionary<string, object?>();
            props.Headers[key] = value;
        }

        private static IEnumerable<string> ExtractTraceContextFromBasicProperties(IReadOnlyBasicProperties props, string key)
        {
            if (props.Headers == null || !props.Headers.TryGetValue(key, out var value))
            {
                return Enumerable.Empty<string>();
            }

            return value switch
            {
                byte[] bytes => new[] { Encoding.UTF8.GetString(bytes) },
                string text => new[] { text },
                _ => Enumerable.Empty<string>()
            };
        }
    }
}
