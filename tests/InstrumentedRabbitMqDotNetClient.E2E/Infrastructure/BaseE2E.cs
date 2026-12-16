using System.Reflection;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Broker;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Containers;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Http;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Tracing;
using Xunit.v3;

[assembly: AssemblyFixture(typeof(Components))]

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure;

/// <summary>
/// <para>Everything that isn't the scenario (E2E-TEST-CODE-RULES.md, rule b):</para>
/// <list type="bullet">
/// <item><description>the components: RabbitMQ, Jaeger and the TestApplication, in containers, started once per run (<see cref="Components"/>);</description></item>
/// <item><description>a fresh trace per scenario: its requests and messages carry it, and its <see cref="Jaeger"/> and <see cref="RabbitMq"/> read only it;</description></item>
/// <item><description>after the scenario, the TestApplication running again if the scenario stopped it;</description></item>
/// <item><description>after the scenario, a failure listing every error the TestApplication logged while it played and the scenario didn't expect (<see cref="TestApplicationLog"/>);</description></item>
/// <item><description>the <see cref="Api"/>, <see cref="Jaeger"/>, <see cref="RabbitMq"/> and <see cref="Containers"/> properties, the only things a scenario calls besides <c>Asserting.That</c>.</description></item>
/// </list>
/// </summary>
public abstract class BaseE2E : IAsyncLifetime
{
    private Components? _components;
    private DateTime _startedAt;

    /// <summary>The APIs, as a client calls them.</summary>
    protected Api Api { get; private set; } = null!;

    /// <summary>Jaeger, showing the scenario's trace.</summary>
    protected Jaeger Jaeger { get; private set; } = null!;

    /// <summary>RabbitMQ, showing the scenario's messages.</summary>
    protected RabbitMq RabbitMq { get; private set; } = null!;

    /// <summary>The components' containers, to stop and start them.</summary>
    protected RunningContainers Containers { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        _components = await TestContext.Current.GetFixture<Components>()
            ?? throw new InvalidOperationException("The Components assembly fixture is missing.");
        await _components.StartAsync(TestContext.Current.CancellationToken);

        _startedAt = DateTime.UtcNow;
        var trace = TraceContext.New();
        Api = new Api(() => _components.TestApplicationUrl, trace);
        Jaeger = new Jaeger(_components.JaegerUrl, trace);
        RabbitMq = new RabbitMq(_components, trace);
        Containers = new RunningContainers(_components, _startedAt);
    }

    public async ValueTask DisposeAsync()
    {
        Api?.Dispose();
        Jaeger?.Dispose();
        RabbitMq?.Dispose();

        if (_components is not null)
        {
            if (!_components.TestApplicationIsRunning)
            {
                await _components.StartTestApplicationAsync(CancellationToken.None);
            }

            await TestApplicationLog.ThrowOnFailuresSinceAsync(_components.TestApplication, _startedAt, ExpectedFailures());
        }

        GC.SuppressFinalize(this);
    }

    private static IReadOnlyCollection<string> ExpectedFailures() =>
        (TestContext.Current.TestMethod as IXunitTestMethod)?.Method
            .GetCustomAttributes<ExpectsTheTestApplicationToLogAttribute>()
            .Select(attribute => attribute.Failure)
            .ToList()
        ?? [];
}
