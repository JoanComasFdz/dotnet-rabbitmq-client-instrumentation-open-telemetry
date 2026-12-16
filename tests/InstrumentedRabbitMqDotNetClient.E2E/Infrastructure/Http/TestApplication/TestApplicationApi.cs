namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Http.TestApplication;

/// <summary>The TestApplication's API: one class per endpoint, named as the app maps it.</summary>
public sealed class TestApplicationApi
{
    internal TestApplicationApi(Requests requests)
    {
        Publish = new PublishEndpoint(requests);
    }

    /// <summary><c>GET /publish</c>: publishes a <c>test.event</c>.</summary>
    public PublishEndpoint Publish { get; }
}
