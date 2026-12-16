using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Networks;
using Testcontainers.RabbitMq;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Containers;

/// <summary>
/// <para>
/// Every component of the system, each in its own container on one network, started once per run, by the first
/// scenario that needs them:
/// </para>
/// <list type="bullet">
/// <item><term>RabbitMQ</term><description>the broker, reached by the app as <c>rabbitmq</c>.</description></item>
/// <item><term>Jaeger</term><description>the tracing backend, receiving the app's spans over OTLP as <c>jaeger</c>.</description></item>
/// <item><term>The TestApplication</term><description>this repository's sample app, built with the library, from its build output.</description></item>
/// </list>
/// <para>Docker Hub images can come from a mirror: set <c>TESTCONTAINERS_HUB_IMAGE_NAME_PREFIX</c> (README).</para>
/// </summary>
public sealed class Components : IAsyncDisposable
{
    private const string RabbitMqImage = "rabbitmq:4.4-management";
    private const string JaegerImage = "jaegertracing/jaeger:2.23.0";
    private const string AspNetImage = "mcr.microsoft.com/dotnet/aspnet:11.0";

    private const string RabbitMqAlias = "rabbitmq";
    private const string JaegerAlias = "jaeger";
    private const string RabbitMqUser = "e2e";
    private const string RabbitMqPassword = "e2e";
    private const string Exchange = "e2e.e.topic";

    /// <summary>The TestApplication's queue: the library names it after the service (<c>AddRabbitMQ(serviceName)</c>).</summary>
    private const string TestApplicationQueue = "RabbitMQTestApplication";

    private const ushort RabbitMqManagementPort = 15672;

    private const ushort JaegerQueryPort = 16686;
    private const ushort JaegerOtlpHttpPort = 4318;
    private const ushort TestApplicationPort = 8080;

    /// <summary>What the TestApplication logs once it consumes and every subscription is bound.</summary>
    private const string TestApplicationReady = "All event subscriptions bound!";

    private readonly SemaphoreSlim _starting = new(1, 1);
    private INetwork? _network;
    private RabbitMqContainer? _rabbitMq;
    private IContainer? _jaeger;
    private IContainer? _testApplication;

    public Uri TestApplicationUrl { get; private set; } = null!;

    public Uri JaegerUrl { get; private set; } = null!;

    /// <summary>RabbitMQ's management HTTP API, with the credentials in <see cref="RabbitMqCredentials"/>.</summary>
    public Uri RabbitMqManagementUrl { get; private set; } = null!;

    public (string User, string Password) RabbitMqCredentials => (RabbitMqUser, RabbitMqPassword);

    public string TestApplicationExchange => Exchange;

    public string TestApplicationDeadLetterQueue => $"{TestApplicationQueue}.dead-letter";

    public IContainer TestApplication => _testApplication ?? throw new InvalidOperationException("The components haven't started.");

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await _starting.WaitAsync(cancellationToken);
        try
        {
            if (_testApplication is not null)
            {
                return;
            }

            _network = new NetworkBuilder().Build();
            await _network.CreateAsync(cancellationToken);

            _rabbitMq = new RabbitMqBuilder(RabbitMqImage)
                .WithNetwork(_network)
                .WithNetworkAliases(RabbitMqAlias)
                .WithUsername(RabbitMqUser)
                .WithPassword(RabbitMqPassword)
                .WithPortBinding(RabbitMqManagementPort, true)
                .Build();

            _jaeger = new ContainerBuilder(JaegerImage)
                .WithNetwork(_network)
                .WithNetworkAliases(JaegerAlias)
                .WithEnvironment("JAEGER_LISTEN_HOST", "0.0.0.0")
                .WithPortBinding(JaegerQueryPort, true)
                .WithWaitStrategy(Wait.ForUnixContainer()
                    .UntilHttpRequestIsSucceeded(request => request.ForPort(JaegerQueryPort).ForPath("/")))
                .Build();

            await Task.WhenAll(_rabbitMq.StartAsync(cancellationToken), _jaeger.StartAsync(cancellationToken));

            _testApplication = new ContainerBuilder(AspNetImage)
                .WithNetwork(_network)
                .WithResourceMapping(DirectoryPath.Of(Path.Combine(AppContext.BaseDirectory, "TestApplication")), DirectoryPath.Of("/app"))
                .WithWorkingDirectory("/app")
                .WithEntrypoint("dotnet", "/app/InstrumentedRabbitMqDotNetClient.TestApplication.dll")
                .WithEnvironment("RABBITMQ_HOST", RabbitMqAlias)
                .WithEnvironment("RABBITMQ_USER", RabbitMqUser)
                .WithEnvironment("RABBITMQ_PASSWORD", RabbitMqPassword)
                .WithEnvironment("RABBITMQ_EXCHANGE", Exchange)
                .WithEnvironment("OTEL_EXPORTER_OTLP_ENDPOINT", $"http://{JaegerAlias}:{JaegerOtlpHttpPort}")
                .WithEnvironment("OTEL_BSP_SCHEDULE_DELAY", "500")
                .WithEnvironment("Logging__Console__FormatterName", "simple")
                // The library's Debug entries too: a scenario reads the log for what it must not show.
                .WithEnvironment("Logging__LogLevel__InstrumentedRabbitMqDotNetClient", "Debug")
                .WithPortBinding(TestApplicationPort, true)
                .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged(TestApplicationReady))
                .Build();

            await _testApplication.StartAsync(cancellationToken);

            TestApplicationUrl = UrlOf(_testApplication, TestApplicationPort);
            JaegerUrl = UrlOf(_jaeger, JaegerQueryPort);
            RabbitMqManagementUrl = UrlOf(_rabbitMq, RabbitMqManagementPort);
        }
        finally
        {
            _starting.Release();
        }
    }

    /// <summary>Whether the TestApplication's container is running: a scenario may have stopped it.</summary>
    public bool TestApplicationIsRunning => TestApplication.State == TestcontainersStates.Running;

    public Task StopTestApplicationAsync(CancellationToken cancellationToken) => TestApplication.StopAsync(cancellationToken);

    /// <summary>
    /// Starts the TestApplication's container again, and waits until this start bound every subscription (the log
    /// still holds the previous start's). Docker maps its port anew.
    /// </summary>
    public async Task StartTestApplicationAsync(CancellationToken cancellationToken)
    {
        var startedAt = DateTime.UtcNow;
        await TestApplication.StartAsync(cancellationToken);

        var until = DateTime.UtcNow.AddSeconds(60);
        while (true)
        {
            var (stdout, _) = await TestApplication.GetLogsAsync(startedAt, DateTime.UtcNow.AddSeconds(1), ct: cancellationToken);
            if (stdout.Contains(TestApplicationReady, StringComparison.Ordinal))
            {
                break;
            }

            if (DateTime.UtcNow > until)
            {
                throw new TimeoutException($"The TestApplication didn't log \"{TestApplicationReady}\" within 60 s of starting again.");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
        }

        TestApplicationUrl = UrlOf(TestApplication, TestApplicationPort);
    }

    private static Uri UrlOf(IContainer container, ushort port) =>
        new UriBuilder(Uri.UriSchemeHttp, container.Hostname, container.GetMappedPublicPort(port)).Uri;

    public async ValueTask DisposeAsync()
    {
        if (_testApplication is not null)
        {
            await _testApplication.DisposeAsync();
        }

        if (_jaeger is not null)
        {
            await _jaeger.DisposeAsync();
        }

        if (_rabbitMq is not null)
        {
            await _rabbitMq.DisposeAsync();
        }

        if (_network is not null)
        {
            await _network.DisposeAsync();
        }

        _starting.Dispose();
    }
}
