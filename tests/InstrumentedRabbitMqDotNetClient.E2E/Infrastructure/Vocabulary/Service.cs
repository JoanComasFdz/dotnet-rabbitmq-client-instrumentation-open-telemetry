using Dunet;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Vocabulary;

/// <summary>A service, as a trace names the one that recorded a span.</summary>
[Union]
public partial record Service
{
    partial record TestApplication;

    partial record Unlisted(string Shown);

    private static readonly Service[] Listed = [new TestApplication()];

    public string ToShownText() => Match(
        testApplication => "RabbitMQTestApplication",
        unlisted => unlisted.Shown);

    public static Service Read(string shown) =>
        Listed.FirstOrDefault(service => service.ToShownText() == shown) ?? new Unlisted(shown);
}
