using System.Net;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Http.TestApplication;

/// <summary>What <c>GET /publish</c> answered: its status and the text it shows.</summary>
public sealed record PublishResponseSnapshot(HttpStatusCode StatusCode, string Shown);
