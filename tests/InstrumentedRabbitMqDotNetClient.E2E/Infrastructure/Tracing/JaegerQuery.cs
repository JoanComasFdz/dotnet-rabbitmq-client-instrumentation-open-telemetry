using System.Diagnostics;
using System.Net;
using System.Text.Json;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Vocabulary;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Tracing;

/// <summary>
/// Reads a trace from Jaeger's query API (<c>GET /api/traces/{traceId}</c>, the one its UI uses), and turns it into
/// a snapshot. The only place that knows Jaeger's JSON.
/// </summary>
internal sealed class JaegerQuery : IDisposable
{
    private const string MessageIdTag = "MessageId";

    private readonly HttpClient _client;

    public JaegerQuery(Uri jaegerUrl)
    {
        _client = new HttpClient { BaseAddress = jaegerUrl, Timeout = TimeSpan.FromSeconds(30) };
    }

    public async Task<TraceSnapshot> ReadTraceAsync(ActivityTraceId traceId, CancellationToken cancellationToken)
    {
        using var response = await _client.GetAsync($"/api/traces/{traceId.ToHexString()}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return new TraceSnapshot([]);
        }

        response.EnsureSuccessStatusCode();
        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);

        var spans = new List<SpanSnapshot>();
        foreach (var trace in json.RootElement.GetProperty("data").EnumerateArray())
        {
            var processes = trace.GetProperty("processes");
            foreach (var span in trace.GetProperty("spans").EnumerateArray())
            {
                var tags = ReadTags(span);
                var serviceName = processes.GetProperty(span.GetProperty("processID").GetString()!).GetProperty("serviceName").GetString()!;
                spans.Add(new SpanSnapshot(
                    span.GetProperty("spanID").GetString()!,
                    ReadParentId(span),
                    Span.Read(span.GetProperty("operationName").GetString()!, tags.GetValueOrDefault(MessageIdTag)),
                    Service.Read(serviceName),
                    tags.GetValueOrDefault("otel.status_code") == "ERROR" || tags.GetValueOrDefault("error") == "true",
                    tags.Values.Any(IsAJsonObject)));
            }
        }

        return new TraceSnapshot(spans);
    }

    private static Dictionary<string, string> ReadTags(JsonElement span) =>
        span.TryGetProperty("tags", out var tags)
            ? tags.EnumerateArray()
                .GroupBy(tag => tag.GetProperty("key").GetString()!)
                .ToDictionary(group => group.Key, group => ValueOf(group.First().GetProperty("value")))
            : [];

    private static bool IsAJsonObject(string value)
    {
        var trimmed = value.Trim();
        return trimmed.StartsWith('{') && trimmed.EndsWith('}');
    }

    private static string ValueOf(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString()!,
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        _ => value.GetRawText()
    };

    private static string? ReadParentId(JsonElement span) =>
        span.TryGetProperty("references", out var references)
            ? references.EnumerateArray()
                .Where(reference => reference.GetProperty("refType").GetString() == "CHILD_OF")
                .Select(reference => reference.GetProperty("spanID").GetString())
                .FirstOrDefault()
            : null;

    public void Dispose() => _client.Dispose();
}
