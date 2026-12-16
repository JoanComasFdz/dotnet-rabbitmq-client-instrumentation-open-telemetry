using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace InstrumentedRabbitMqDotNetClient.Connection;

internal class ConnectionManager : IConnectionManager, IAsyncDisposable, IDisposable
{
    private readonly ILogger<ConnectionManager> _logger;
    private readonly IFluentConnector _fluentConnector;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;

    public ConnectionManager(ILogger<ConnectionManager> logger, IFluentConnector fluentConnector)
    {
        _logger = logger;
        _fluentConnector = fluentConnector;
    }

    public async Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken = default)
    {
        if (_connection is not null)
        {
            return _connection;
        }

        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_connection is null)
            {
                _logger.LogDebug("Connecting to RabbitMQ...");

                _connection = await _fluentConnector
                    .TryFor(TimeSpan.FromMinutes(3))
                    .RetryEvery(TimeSpan.FromSeconds(10))
                    .ConnectAsync(cancellationToken)
                    .ConfigureAwait(false);

                _logger.LogInformation("Connected to RabbitQM at '{Host}'.", _connection.Endpoint.HostName);
            }

            return _connection;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.CloseAsync().ConfigureAwait(false);
            await _connection.DisposeAsync().ConfigureAwait(false);
            _connection = null;
        }

        _lock.Dispose();
        GC.SuppressFinalize(this);
    }

    public void Dispose()
    {
        DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
