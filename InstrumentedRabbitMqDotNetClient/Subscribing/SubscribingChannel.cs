using RabbitMQ.Client;

namespace InstrumentedRabbitMqDotNetClient.Subscribing;

internal interface ISubscribingChannel
{
    /// <summary>The channel, once <c>RabbitMQInitializerHostedService</c> has opened it.</summary>
    /// <exception cref="System.InvalidOperationException">It hasn't been opened yet.</exception>
    public IChannel Channel { get; }

    /// <summary>Whether the channel has been opened.</summary>
    public bool HasChannel { get; }
}

internal sealed class SubscribingChannel : ISubscribingChannel
{
    private IChannel? _channel;

    public IChannel Channel => _channel
        ?? throw new System.InvalidOperationException("The channel isn't open yet: RabbitMQInitializerHostedService opens it at startup.");

    public bool HasChannel => _channel is not null;

    public void SetChannel(IChannel channel) => _channel = channel;
}