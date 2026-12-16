using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Vocabulary;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Http.TestApplication;

/// <summary>The TestApplication's API: one property per endpoint, named as the app maps it.</summary>
public sealed class TestApplicationApi
{
    internal TestApplicationApi(Requests requests)
    {
        Publish = new PublishEndpoint(requests, new Endpoint.Publish(), "/publish");
        PublishFailing = new PublishEndpoint(requests, new Endpoint.PublishFailing(), "/publish-failing");
    }

    /// <summary><c>GET /publish</c>: publishes a <c>test.event</c>.</summary>
    public PublishEndpoint Publish { get; }

    /// <summary><c>GET /publish-failing</c>: publishes a <c>test.event.failing</c>, whose handler always fails.</summary>
    public PublishEndpoint PublishFailing { get; }
}
