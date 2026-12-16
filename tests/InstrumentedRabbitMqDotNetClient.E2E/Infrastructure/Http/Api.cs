using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Http.TestApplication;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Http;

/// <summary>The APIs as a client calls them. Every request carries the scenario's trace.</summary>
public sealed class Api : IDisposable
{
    private readonly Requests _requests;

    /// <param name="testApplicationUrl">Where the TestApplication answers now: Docker maps its port anew when it restarts.</param>
    public Api(Func<Uri> testApplicationUrl, TraceContext trace)
    {
        _requests = new Requests(testApplicationUrl, trace);
        TestApplication = new TestApplicationApi(_requests);
    }

    /// <summary>The TestApplication: this repository's sample app, which publishes and subscribes with the library.</summary>
    public TestApplicationApi TestApplication { get; }

    public void Dispose() => _requests.Dispose();
}
