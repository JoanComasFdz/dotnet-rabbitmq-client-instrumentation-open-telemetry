using System;
using System.Threading;
using System.Threading.Tasks;
using InstrumentedRabbitMqDotNetClient.Contracts;

namespace InstrumentedRabbitMqDotNetClient.Publishing
{
    /// <summary>
    /// <para>
    /// Allows to publish an event in the event bus.
    /// </para>
    /// <para>
    /// Get this interface injected in your class whenever an event needs to be publish.
    /// </para>
    /// </summary>
    public interface IEventPublisher
    {
        /// <summary>
        /// Publishes an event in the event bus.
        /// </summary>
        /// <param name="theEvent">The event to be published. It will be serialized as JSON before passed as payload.</param>
        /// <param name="cancellationToken">Cancels the publishing operation.</param>
        Task PublishAsync(IEvent theEvent, CancellationToken cancellationToken = default);

        /// <summary>
        /// Publishes an event in the event bus, blocking until it has been sent.
        /// </summary>
        /// <param name="theEvent">The event to be published. It will be serialized as JSON before passed as payload.</param>
        [Obsolete("RabbitMQ.Client is fully asynchronous since version 7. Use PublishAsync instead.")]
        void Publish(IEvent theEvent);
    }
}
