namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Containers;

/// <summary>The components' containers, as an operator starts and stops them.</summary>
public sealed class RunningContainers
{
    internal RunningContainers(Components components)
    {
        TestApplication = new TestApplicationContainer(components);
    }

    /// <summary>The TestApplication's container. BaseE2E starts it again after a scenario that left it stopped.</summary>
    public TestApplicationContainer TestApplication { get; }
}

/// <summary>The TestApplication's container.</summary>
public sealed class TestApplicationContainer
{
    private readonly Components _components;

    internal TestApplicationContainer(Components components)
    {
        _components = components;
    }

    /// <summary>Stops the app, as a deploy or a crash would: its consumer leaves RabbitMQ.</summary>
    public Task StopAsync() => _components.StopTestApplicationAsync(TestContext.Current.CancellationToken);

    /// <summary>Starts the app again, and waits until it consumes again.</summary>
    public Task StartAsync() => _components.StartTestApplicationAsync(TestContext.Current.CancellationToken);
}
