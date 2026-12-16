using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Containers;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Http;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Tracing;

[assembly: AssemblyFixture(typeof(Components))]

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure;

/// <summary>
/// <para>Everything that isn't the scenario (E2E-TEST-CODE-RULES.md, rule b):</para>
/// <list type="bullet">
/// <item><description>the components: RabbitMQ, Jaeger and the TestApplication, in containers, started once per run (<see cref="Components"/>);</description></item>
/// <item><description>a fresh trace per scenario: its requests carry it, and its <see cref="Jaeger"/> reads only it;</description></item>
/// <item><description>after the scenario, a failure listing every error the TestApplication logged while it played (<see cref="TestApplicationLog"/>);</description></item>
/// <item><description>the <see cref="Api"/> and <see cref="Jaeger"/> properties, the only things a scenario calls besides <c>Asserting.That</c>.</description></item>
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

    public async ValueTask InitializeAsync()
    {
        _components = await TestContext.Current.GetFixture<Components>()
            ?? throw new InvalidOperationException("The Components assembly fixture is missing.");
        await _components.StartAsync(TestContext.Current.CancellationToken);

        _startedAt = DateTime.UtcNow;
        var trace = TraceContext.New();
        Api = new Api(_components.TestApplicationUrl, trace);
        Jaeger = new Jaeger(_components.JaegerUrl, trace);
    }

    public async ValueTask DisposeAsync()
    {
        Api?.Dispose();
        Jaeger?.Dispose();

        if (_components is not null)
        {
            await TestApplicationLog.ThrowOnFailuresSinceAsync(_components.TestApplication, _startedAt);
        }

        GC.SuppressFinalize(this);
    }
}
