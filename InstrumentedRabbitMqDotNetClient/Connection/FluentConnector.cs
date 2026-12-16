using InstrumentedRabbitMqDotNetClient.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace InstrumentedRabbitMqDotNetClient.Connection
{
    internal sealed class FluentConnector : IFluentConnector
    {
        private readonly ILogger<FluentConnector> _logger;
        private readonly IConnectionFactory _connectionFactory;

        public FluentConnector(
            ILogger<FluentConnector> logger,
            IConnectionFactory connectionFactory)
        {
            _logger = logger;
            _connectionFactory = connectionFactory;
        }

        public FluentConnectorWithDurationAndInterval TryFor(TimeSpan tryToConnectForThisPeriodOfTime)
        {
            var until = DateTime.UtcNow.Add(tryToConnectForThisPeriodOfTime);
            return new FluentConnectorWithDurationAndInterval(_logger, _connectionFactory, until);
        }
    }

    internal sealed class FluentConnectorWithDurationAndInterval
    {
        private readonly ILogger<FluentConnector> _logger;
        private readonly IConnectionFactory _connectionFactory;
        private readonly DateTime _until;

        public FluentConnectorWithDurationAndInterval(
            ILogger<FluentConnector> logger,
            IConnectionFactory connectionFactory,
            in DateTime until)
        {
            _logger = logger;
            _connectionFactory = connectionFactory;
            _until = until;
        }

        public FluentConnectorToConnect RetryEvery(TimeSpan interval)
        {
            return new FluentConnectorToConnect(_logger, _connectionFactory, _until, interval);
        }
    }

    internal sealed class FluentConnectorToConnect
    {
        private readonly ILogger<FluentConnector> _logger;
        private readonly IConnectionFactory _connectionFactory;
        private readonly DateTime _until;
        private readonly TimeSpan _interval;

        public FluentConnectorToConnect(
            ILogger<FluentConnector> logger,
            IConnectionFactory connectionFactory,
            in DateTime until,
            TimeSpan interval)
        {
            _logger = logger;
            _connectionFactory = connectionFactory;
            _until = until;
            _interval = interval;
        }

        public async Task<IConnection> ConnectAsync(CancellationToken cancellationToken = default)
        {
            IConnection? result = null;
            Exception? connectionException;
            do
            {
                connectionException = null;
                try
                {
                    result = await _connectionFactory.CreateConnectionAsync(cancellationToken).ConfigureAwait(false);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    _logger.ConnectionFailed(_interval.TotalSeconds, _until, e.Message);
                    connectionException = e;

                    await Task.Delay(_interval, cancellationToken).ConfigureAwait(false);
                }

            } while (connectionException != null && _until > DateTime.UtcNow);

            if (result == null)
            {
                throw new TimeoutException($"Could not connect to RabbitMQ before {_until:u}.", connectionException);
            }

            return result;
        }
    }
}