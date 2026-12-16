namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Containers;

/// <summary>
/// What the TestApplication logged during the scenario: the lines that show an event's body. Every event is serialized
/// with its <c>EventName</c> property, so a body shows as <c>"EventName":</c>.
/// </summary>
public sealed record TestApplicationLogSnapshot(IReadOnlyList<string> LinesShowingAMessageBody)
{
    private const string BodyMarker = "\"EventName\":";

    internal static TestApplicationLogSnapshot Of(string log) =>
        new(log.Split('\n')
            .Where(line => line.Contains(BodyMarker, StringComparison.Ordinal))
            .Select(line => line.Trim())
            .ToList());
}
