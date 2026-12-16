using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Broker;

/// <summary>
/// RabbitMQ's management HTTP API: the only place that knows its paths and JSON. Every message the scenario publishes
/// carries the scenario's trace in its <c>traceparent</c> header, which is also how a queue's messages are told apart.
/// </summary>
internal sealed class ManagementApi : IDisposable
{
    private const string VirtualHost = "%2F";

    private readonly HttpClient _client;

    public ManagementApi(Uri managementUrl, (string User, string Password) credentials)
    {
        _client = new HttpClient { BaseAddress = managementUrl, Timeout = TimeSpan.FromSeconds(30) };
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes($"{credentials.User}:{credentials.Password}")));
    }

    public async Task PublishAsync(string exchange, string routingKey, string body, TraceContext trace, CancellationToken cancellationToken)
    {
        var message = new JsonObject
        {
            ["routing_key"] = routingKey,
            ["payload"] = body,
            ["payload_encoding"] = "string",
            ["properties"] = new JsonObject
            {
                ["delivery_mode"] = 2,
                ["headers"] = new JsonObject { ["traceparent"] = trace.ToTraceparent() }
            }
        };

        using var response = await _client.PostAsJsonAsync($"/api/exchanges/{VirtualHost}/{Uri.EscapeDataString(exchange)}/publish", message, cancellationToken);
        response.EnsureSuccessStatusCode();
        var routed = await response.Content.ReadFromJsonAsync<JsonObject>(cancellationToken);
        if (routed?["routed"]?.GetValue<bool>() != true)
        {
            throw new InvalidOperationException($"RabbitMQ routed \"{routingKey}\" to no queue on {exchange}.");
        }
    }

    /// <summary>The routing keys of the queue's messages that carry the trace, left in the queue; none when there is no such queue.</summary>
    public async Task<IReadOnlyList<string>> PeekRoutingKeysAsync(string queue, TraceContext trace, CancellationToken cancellationToken)
    {
        var request = new JsonObject { ["count"] = 1000, ["ackmode"] = "ack_requeue_true", ["encoding"] = "auto" };
        using var response = await _client.PostAsJsonAsync($"/api/queues/{VirtualHost}/{Uri.EscapeDataString(queue)}/get", request, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            // No such queue: it holds nothing.
            return [];
        }

        response.EnsureSuccessStatusCode();
        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);

        var traceId = trace.TraceId.ToHexString();
        return json.RootElement.EnumerateArray()
            .Where(message => CarriesTrace(message, traceId))
            .Select(message => message.GetProperty("routing_key").GetString()!)
            .ToList();
    }

    private static bool CarriesTrace(JsonElement message, string traceId) =>
        message.GetProperty("properties").TryGetProperty("headers", out var headers)
        && headers.TryGetProperty("traceparent", out var traceparent)
        && traceparent.GetString()?.Contains(traceId, StringComparison.Ordinal) == true;

    public void Dispose() => _client.Dispose();
}
