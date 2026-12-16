using System.Net;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Vocabulary;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Http.TestApplication;

/// <summary>What a publishing endpoint answered: its status and the text it shows.</summary>
public sealed record PublishResponseSnapshot(Endpoint Endpoint, HttpStatusCode StatusCode, string Shown);
