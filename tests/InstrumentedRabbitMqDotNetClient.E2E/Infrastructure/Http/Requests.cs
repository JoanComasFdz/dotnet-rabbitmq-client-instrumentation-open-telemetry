namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Http;

/// <summary>
/// The only way to the network for an endpoint class: one HTTP client per scenario, whose every request carries the
/// scenario's trace in its <c>traceparent</c> header.
/// </summary>
public sealed class Requests : IDisposable
{
    private readonly HttpClient _client;
    private readonly Func<Uri> _baseAddress;

    internal Requests(Func<Uri> baseAddress, TraceContext trace)
    {
        _baseAddress = baseAddress;
        _client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        _client.DefaultRequestHeaders.Add("traceparent", trace.ToTraceparent());
    }

    internal async Task<Response> GetAsync(string path)
    {
        using var response = await _client.GetAsync(new Uri(_baseAddress(), path), TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        return new Response(response.StatusCode, body);
    }

    public void Dispose() => _client.Dispose();
}

/// <summary>What an endpoint answered.</summary>
internal sealed record Response(System.Net.HttpStatusCode StatusCode, string Body);
