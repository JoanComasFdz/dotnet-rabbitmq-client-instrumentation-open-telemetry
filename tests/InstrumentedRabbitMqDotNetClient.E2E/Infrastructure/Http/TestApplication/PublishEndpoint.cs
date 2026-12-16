using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Vocabulary;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Http.TestApplication;

/// <summary>An endpoint that publishes an event and says so (<c>GET /publish</c>, <c>GET /publish-failing</c>).</summary>
public sealed class PublishEndpoint
{
    private readonly Requests _requests;
    private readonly Endpoint _endpoint;
    private readonly string _path;
    private Response? _lastResponse;

    internal PublishEndpoint(Requests requests, Endpoint endpoint, string path)
    {
        _requests = requests;
        _endpoint = endpoint;
        _path = path;
    }

    /// <summary>Calls the endpoint.</summary>
    public async Task GetAsync()
    {
        _lastResponse = await _requests.GetAsync(_path);
    }

    /// <summary>What the endpoint answered to the last call.</summary>
    public Task<PublishResponseSnapshot> ReadAsync()
    {
        var response = _lastResponse ?? throw new InvalidOperationException($"{_endpoint.ToShownText()} hasn't been called yet.");
        return Task.FromResult(new PublishResponseSnapshot(_endpoint, response.StatusCode, response.Body));
    }
}
