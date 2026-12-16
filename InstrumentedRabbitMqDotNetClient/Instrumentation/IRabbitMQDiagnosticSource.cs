using System;
using System.Diagnostics;
using RabbitMQ.Client;

namespace InstrumentedRabbitMqDotNetClient.Instrumentation
{
    /// <summary>
    /// <para>
    /// Creates the spans (activities) of publishing and processing a message, named and tagged by OpenTelemetry's
    /// semantic conventions for RabbitMQ, and carries the trace context in the message's headers.
    /// </para>
    /// </summary>
    internal interface IRabbitMQDiagnosticSource
    {
        /// <summary>
        /// Starts the producer span of publishing a message, and injects its trace context into the message's headers.
        /// It never records the message's body: an event's content can be personal or secret, and traces are kept and
        /// shown widely.
        /// </summary>
        /// <param name="props">The properties of the message being published; its headers receive the trace context.</param>
        /// <param name="exchange">The exchange the message is published to.</param>
        /// <param name="routingKey">The message's routing key: the event's name.</param>
        /// <returns>The span, already started.</returns>
        Activity StartSend(IBasicProperties props, string exchange, string routingKey);

        /// <summary>
        /// Starts the consumer span of processing a message, as a child of the span that published it (read from the
        /// message's headers).
        /// </summary>
        /// <param name="props">The properties of the message received.</param>
        /// <param name="exchange">The exchange the message was published to.</param>
        /// <param name="routingKey">The message's routing key: the event's name.</param>
        /// <param name="queue">The queue it was consumed from.</param>
        /// <param name="deliveryTag">The delivery tag RabbitMQ gave it on this channel.</param>
        /// <returns>The span, already started.</returns>
        Activity StartProcess(IReadOnlyBasicProperties props, string exchange, string routingKey, string queue, ulong deliveryTag);

        /// <summary>
        /// <para>
        /// Stops a span started by <see cref="StartSend"/> or <see cref="StartProcess"/>, as failed with the error's type
        /// when there is one.
        /// </para>
        /// </summary>
        /// <param name="activity">The span to stop.</param>
        /// <param name="error">What failed, or <c>null</c> when it succeeded.</param>
        void Stop(Activity activity, Exception? error = null);
    }
}
