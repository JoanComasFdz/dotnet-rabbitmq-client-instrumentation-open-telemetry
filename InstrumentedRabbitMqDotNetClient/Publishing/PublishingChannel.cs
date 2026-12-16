using RabbitMQ.Client;

namespace InstrumentedRabbitMqDotNetClient.Publishing;

internal interface IPublishingChannel
{
    public IChannel Channel { get; }
}

internal class PublishingChannel : IPublishingChannel
{
    private IChannel _channel;

    public IChannel Channel => _channel;

    public void SetChannel(IChannel channel) => _channel = channel;
}