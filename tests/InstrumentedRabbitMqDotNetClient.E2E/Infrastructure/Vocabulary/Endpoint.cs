using Dunet;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Vocabulary;

/// <summary>An endpoint of the TestApplication's API, as a trace names the request it served.</summary>
[Union]
public partial record Endpoint
{
    partial record Publish;

    partial record Unlisted(string Shown);

    private static readonly Endpoint[] Listed = [new Publish()];

    public string ToShownText() => Match(
        publish => "GET /publish",
        unlisted => unlisted.Shown);

    public static Endpoint Read(string shown) =>
        Listed.FirstOrDefault(endpoint => endpoint.ToShownText() == shown) ?? new Unlisted(shown);
}
