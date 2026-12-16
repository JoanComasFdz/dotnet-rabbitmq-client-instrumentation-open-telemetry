using InstrumentedRabbitMqDotNetClient.Connection;
using Microsoft.Extensions.Hosting;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Threading;
using InstrumentedRabbitMqDotNetClient;
using RabbitMQ.Client;
using InstrumentedRabbitMqDotNetClient.Subscribing;
using InstrumentedRabbitMqDotNetClient.Publishing;

internal sealed class RabbitMQInitializerHostedService(
    RabbitMQConfiguration configuration,
    IConnectionManager connectionManager,
    SubscribingChannel subscribingChannel,
    PublishingChannel publishingChannel) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        // Establish the connection
        var connection = await connectionManager.GetConnectionAsync(cancellationToken).ConfigureAwait(false);

        // Subscribing
        var subscriptionChannel = await connection.CreateChannelAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        await subscriptionChannel.ExchangeDeclareAsync(exchange: configuration.Exchange, type: ExchangeType.Topic, durable: true, cancellationToken: cancellationToken).ConfigureAwait(false);
        // A message whose handler fails is rejected and goes, through this exchange, to a queue of the same name.
        await subscriptionChannel.ExchangeDeclareAsync(exchange: configuration.DeadLetterName, type: ExchangeType.Fanout, durable: true, cancellationToken: cancellationToken).ConfigureAwait(false);
        await subscriptionChannel.QueueDeclareAsync(configuration.DeadLetterName, durable: true, exclusive: false, autoDelete: false, cancellationToken: cancellationToken).ConfigureAwait(false);
        await subscriptionChannel.QueueBindAsync(configuration.DeadLetterName, configuration.DeadLetterName, routingKey: string.Empty, cancellationToken: cancellationToken).ConfigureAwait(false);

        // Not auto-deleted: the queue, and the events routed to it, outlive the app while it is stopped or restarting.
        await subscriptionChannel.QueueDeclareAsync(
            configuration.QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: new Dictionary<string, object?> { ["x-dead-letter-exchange"] = configuration.DeadLetterName },
            cancellationToken: cancellationToken).ConfigureAwait(false);
        await subscriptionChannel.BasicQosAsync(0, 1, false, cancellationToken).ConfigureAwait(false);

        subscribingChannel.SetChannel(subscriptionChannel);

        // Publishing
        var publishingChannelInstance = await connection.CreateChannelAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        await publishingChannelInstance.ExchangeDeclareAsync(exchange: configuration.Exchange, type: ExchangeType.Topic, durable: true, cancellationToken: cancellationToken).ConfigureAwait(false);
        publishingChannel.SetChannel(publishingChannelInstance);
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        // No need to close the connection, it is handled by the ConnectionManager
        return Task.CompletedTask;
    }
}
