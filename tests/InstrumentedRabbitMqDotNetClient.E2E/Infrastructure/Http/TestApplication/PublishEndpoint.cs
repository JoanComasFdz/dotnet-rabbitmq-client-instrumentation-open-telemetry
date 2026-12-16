namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Http.TestApplication;

/// <summary><c>GET /publish</c>: the TestApplication publishes a <c>test.event</c> and says so.</summary>
public sealed class PublishEndpoint
{
    private const string Path = "/publish";

    private readonly Requests _requests;
    private Response? _lastResponse;

    internal PublishEndpoint(Requests requests)
    {
        _requests = requests;
    }

    /// <summary>Calls the endpoint.</summary>
    public async Task GetAsync()
    {
        _lastResponse = await _requests.GetAsync(Path);
    }

    /// <summary>What the endpoint answered to the last call.</summary>
    public Task<PublishResponseSnapshot> ReadAsync()
    {
        var response = _lastResponse ?? throw new InvalidOperationException($"{Path} hasn't been called yet.");
        return Task.FromResult(new PublishResponseSnapshot(response.StatusCode, response.Body));
    }
}
