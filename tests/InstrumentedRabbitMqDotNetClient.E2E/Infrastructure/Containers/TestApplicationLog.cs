using DotNet.Testcontainers.Containers;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Containers;

/// <summary>
/// What the TestApplication logged while a scenario played. A scenario fails on any error or critical entry
/// (a handler that threw, a publish that failed), even when what it checks passed, unless the scenario expects it
/// (<see cref="ExpectsTheTestApplicationToLogAttribute"/>).
/// </summary>
internal static class TestApplicationLog
{
    // The simple console formatter's level prefixes (the container is started with it).
    private static readonly string[] FailureLevels = ["fail: ", "crit: "];

    public static async Task ThrowOnFailuresSinceAsync(IContainer testApplication, DateTime since, IReadOnlyCollection<string> expected)
    {
        var (stdout, stderr) = await testApplication.GetLogsAsync(since, DateTime.UtcNow.AddSeconds(1));
        var lines = (stdout + Environment.NewLine + stderr).Split('\n');
        var failures = lines
            .Select((line, index) => (line, index))
            .Where(entry => FailureLevels.Any(level => entry.line.StartsWith(level, StringComparison.Ordinal)))
            .Select(entry => string.Join(Environment.NewLine, lines.Skip(entry.index).Take(3)))
            .Where(failure => !expected.Any(text => failure.Contains(text, StringComparison.Ordinal)))
            .ToList();

        if (failures.Count > 0)
        {
            throw new InvalidOperationException(
                $"The TestApplication logged {failures.Count} failure(s) during the scenario:{Environment.NewLine}{string.Join(Environment.NewLine, failures)}");
        }
    }
}
