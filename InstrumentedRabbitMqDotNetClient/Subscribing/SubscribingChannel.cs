using RabbitMQ.Client;

namespace InstrumentedRabbitMqDotNetClient.Subscribing;

internal interface ISubscribingChannel
{
    public IChannel Channel { get; }
}

internal class SubscribingChannel : ISubscribingChannel
{
    private IChannel _channel;

    public IChannel Channel => _channel;

    public void SetChannel(IChannel channel) => _channel = channel;
}