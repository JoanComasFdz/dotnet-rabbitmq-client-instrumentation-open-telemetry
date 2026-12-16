namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Containers;

/// <summary>The components' containers, as an operator starts and stops them.</summary>
public sealed class RunningContainers
{
    internal RunningContainers(Components components, DateTime scenarioStartedAt)
    {
        TestApplication = new TestApplicationContainer(components, scenarioStartedAt);
    }

    /// <summary>The TestApplication's container. BaseE2E starts it again after a scenario that left it stopped.</summary>
    public TestApplicationContainer TestApplication { get; }
}

/// <summary>The TestApplication's container.</summary>
public sealed class TestApplicationContainer
{
    private readonly Components _components;
    private readonly DateTime _scenarioStartedAt;

    internal TestApplicationContainer(Components components, DateTime scenarioStartedAt)
    {
        _components = components;
        _scenarioStartedAt = scenarioStartedAt;
    }

    /// <summary>Stops the app, as a deploy or a crash would: its consumer leaves RabbitMQ.</summary>
    public Task StopAsync() => _components.StopTestApplicationAsync(TestContext.Current.CancellationToken);

    /// <summary>Starts the app again, and waits until it consumes again.</summary>
    public Task StartAsync() => _components.StartTestApplicationAsync(TestContext.Current.CancellationToken);

    /// <summary>What the app logged since the scenario started, down to the library's Debug entries.</summary>
    public async Task<TestApplicationLogSnapshot> ReadLogAsync()
    {
        var (stdout, stderr) = await _components.TestApplication.GetLogsAsync(
            _scenarioStartedAt, DateTime.UtcNow.AddSeconds(1), ct: TestContext.Current.CancellationToken);
        return TestApplicationLogSnapshot.Of(stdout + Environment.NewLine + stderr);
    }
}
