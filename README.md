# dotnet-rabbitmq-client-instrumentation-open-telemetry

[![CI](https://github.com/JoanComasFdz/dotnet-rabbitmq-client-instrumentation-open-telemetry/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/JoanComasFdz/dotnet-rabbitmq-client-instrumentation-open-telemetry/actions/workflows/ci.yml)

A RabbitMQ client for ASP.NET Core 11 with OpenTelemetry instrumentation, so that events are traced from the request
that publishes them to the handlers that process them, in any distributed tracing system.

![Instrumented RabbitMQ in Jaeger](https://i.imgur.com/7TyJBVR.png)

## Try it

1. Start RabbitMQ:
```bash
docker run -d --name rabbitmq -p 5672:5672 -p 15672:15672 rabbitmq:4-management
```

2. Start Jaeger (its UI on 16686, OTLP over HTTP on 4318):
```bash
docker run -d --name jaeger -p 16686:16686 -p 4318:4318 jaegertracing/jaeger:2.23.0
```

3. Run the TestApplication (its settings come from `Properties/launchSettings.json`):
```bash
dotnet run --project InstrumentedRabbitMqDotNetClient.TestApplication
```

4. Publish an event: `GET http://localhost:5000/publish` (or the first request in `api.http`).

5. Open Jaeger at http://localhost:16686, select the service `RabbitMQTestApplication`, click **Find Traces**, and
   open the trace `RabbitMQTestApplication: GET /publish`.

## How to use

### Configure
The library reads its settings from environment variables, and `AddRabbitMQ` throws at startup if one is missing:

| Variable | What |
|---|---|
| `RABBITMQ_HOST` | The RabbitMQ server's host name. |
| `RABBITMQ_EXCHANGE` | The topic exchange to publish to and consume from. |
| `RABBITMQ_USER` | The user to connect as. |
| `RABBITMQ_PASSWORD` | Its password. |

### Register it in Program
1. Add `AddRabbitMqInstrumentation()` to your OpenTelemetry tracing:

```csharp
builder.Services.AddOpenTelemetry().WithTracing(tracerProviderBuilder =>
{
    tracerProviderBuilder
        .AddOtlpExporter(opt => ...)
        .AddSource(serviceName)
        .SetResourceBuilder(ResourceBuilder.CreateDefault()
            .AddService(serviceName, serviceVersion))
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        ...
        .AddRabbitMqInstrumentation(); // <- This line
});
```

2. Add RabbitMQ; the argument is the name of your app's queue:
```csharp
builder.Services.AddRabbitMQ(serviceName);
```

### Create an event
Declare a `record` that implements `IEvent`. Its `EventName` is the routing key, and it needs a public parameterless
constructor: the library creates one to read the name.
```csharp
public record MyEvent : IEvent
{
    public string EventName => "my.event";
}
```

### Publish an event
Inject `IEventPublisher` and call `PublishAsync`. The event is serialized as JSON.

- In a minimal API method:
    ```csharp
    async Task<string> Publish([FromServices] IEventPublisher eventPublisher, CancellationToken cancellationToken)
    {
        await eventPublisher.PublishAsync(new MyEvent(), cancellationToken);
        return "Published";
    }

    app.MapGet("/publish", Publish);
    ```
- In a class:
    ```csharp
    public class MyClass(IEventPublisher eventPublisher)
    {
        public async Task DoSomethingAsync()
        {
            await eventPublisher.PublishAsync(new MyEvent());
        }
    }
    ```

### Subscribe to an event
Create a class that implements `IEventSubscription<MyEvent>`. The library finds it at startup (in your app's own
assembly), binds your queue to the event's routing key, and creates a new instance, with its dependencies injected,
for every message. `operationId` is the trace's ID, for your logs.
```csharp
public class MyEventSubscription : IEventSubscription<MyEvent>
{
    public Task HandleEventAsync(MyEvent receivedEvent, string operationId)
    {
        // Your logic here.
        return Task.CompletedTask;
    }
}
```

### When a handler fails
A message whose `HandleEventAsync` throws is not retried and not lost: it is rejected into the queue's dead-letter
queue, `<queue name>.dead-letter` (a fanout exchange and a durable queue of that name, declared at startup). Inspect or
re-publish it from RabbitMQ's management UI.

The queue is durable and not auto-deleted, and messages are published persistent: events published while your app is
stopped or restarting wait in its queue.

### Upgrading from 5.x
`IEventPublisher.Publish` is gone: await `PublishAsync` instead. RabbitMQ.Client 7 can only publish asynchronously,
and blocking on it ties up a thread-pool thread until RabbitMQ answers.

5.x declared the queue as auto-deleted and without a dead-letter exchange. RabbitMQ refuses to declare an existing
queue with other settings (`PRECONDITION_FAILED`), so delete your app's queue once, with your app stopped, before
starting it with 6.0:
```bash
docker exec rabbitmq rabbitmqctl delete_queue <queue name>
```

## Instrumentation
The approach comes from my repo [dotnet-rabbitmq-client-instrumentation-app-insights](https://github.com/JoanComasFdz/dotnet-rabbitmq-client-instrumentation-app-insights),
with Application Insights replaced by OpenTelemetry. It is based on:
- https://www.mytechramblings.com/posts/getting-started-with-opentelemetry-and-dotnet-core/
- https://github.com/karlospn/opentelemetry-tracing-demo

### How it works
Every part of the library that traces goes through `RabbitMQDiagnosticSource` (in `Instrumentation/`), which creates
the spans with an `ActivitySource` named `RabbitMqClient` (the source `AddRabbitMqInstrumentation()` adds):
- `EventPublisher` starts a producer span for every publish, and the trace context goes into the message's headers
  (W3C `traceparent`).
- `RabbitMQSubscriberHostedService` reads it back from the headers and starts a consumer span as its child, so the
  handler's work, and whatever it publishes in turn, joins the same trace.

### What the spans record
The spans follow OpenTelemetry's [semantic conventions for RabbitMQ](https://opentelemetry.io/docs/specs/semconv/messaging/rabbitmq/) (v1.46.0):

| | Publishing (producer) | Processing (consumer) |
|---|---|---|
| Span name | `publish {exchange}:{routing key}` | `process {exchange}:{routing key}:{queue}` |
| `messaging.system.name` | `rabbitmq` | `rabbitmq` |
| `messaging.operation.type` / `.name` | `send` / `publish` | `process` / `process` |
| `messaging.destination.name` | `{exchange}:{routing key}` | `{exchange}:{routing key}:{queue}` |
| `rabbitmq.destination.routing_key` | the event's name | the event's name |
| `rabbitmq.message.delivery_tag` | | the delivery tag |
| `server.address` / `server.port` | `RABBITMQ_HOST` / 5672 | `RABBITMQ_HOST` / 5672 |
| `error.type` | the exception's type, when publishing fails | the exception's type, when the handler fails |

They never record the message's body. These conventions are still in development, and RabbitMQ.Client's own
instrumentation (`RabbitMQ.Client.*` sources) uses an older generation of the same names.

## End-to-end tests
`tests/InstrumentedRabbitMqDotNetClient.E2E` plays scenarios against every component, each in its own container
([Testcontainers](https://dotnet.testcontainers.org/)): RabbitMQ, Jaeger, and the TestApplication built with this
library. A scenario calls the TestApplication's API with its own trace, and checks in Jaeger that the trace went through
RabbitMQ and back: the request, each event sent, and each event processed, every span the child of the one before it.

Run them (Docker needed; without it the scenarios are skipped):
```bash
dotnet test --project tests/InstrumentedRabbitMqDotNetClient.E2E
```

If Docker Hub limits your pulls, take its images from a mirror:
```bash
TESTCONTAINERS_HUB_IMAGE_NAME_PREFIX=mirror.gcr.io dotnet test --project tests/InstrumentedRabbitMqDotNetClient.E2E
```

The [CI workflow](.github/workflows/ci.yml) builds the solution and runs them on every pull request and every push to `main`.

How to write one: [E2E-TEST-CODE-RULES.md](tests/InstrumentedRabbitMqDotNetClient.E2E/E2E-TEST-CODE-RULES.md).

## Further work
MassTransit uses a different approach, worth exploring:
- https://masstransit-project.com/advanced/monitoring/diagnostic-source.html
- https://github.com/alexeyzimarev/ndc-2020-talk-tracetrace/
- [![OpenMetrics, OpenTracing, OpenTelemetry - are we there yet? - Alexey Zimarev - NDC Oslo 2020](https://img.youtube.com/vi/0vl-4OhPyQY/0.jpg)](https://www.youtube.com/watch?v=0vl-4OhPyQY)

### Features
- [x] Upgrade to .NET 8.
- [x] Upgrade to .NET 11.
- [x] Upgrade to RabbitMQ.Client 7 (fully async API, `IEventPublisher.PublishAsync`).
- [x] End-to-end tests with Testcontainers.
- [x] Reuse same connection in both publishing and subscribing.
- [ ] Rename to `JoanComasFdz.RabbitMQ`.
- [ ] Allow publishing to different exchanges.
- [ ] IEvent should follow cloud standard events.