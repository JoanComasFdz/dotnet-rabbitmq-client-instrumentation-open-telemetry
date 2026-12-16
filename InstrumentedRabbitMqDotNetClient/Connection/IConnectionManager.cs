using System.Threading;
using System.Threading.Tasks;
using RabbitMQ.Client;

namespace InstrumentedRabbitMqDotNetClient.Connection
{
    internal interface IConnectionManager
    {
        Task<IConnection> GetConnectionAsync(CancellationToken cancellationToken = default);
    }
}
