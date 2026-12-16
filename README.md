# dotnet-rabbitmq-client-instrumentation-app-insights

[![CI](https://github.com/JoanComasFdz/dotnet-rabbitmq-client-instrumentation-open-telemetry/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/JoanComasFdz/dotnet-rabbitmq-client-instrumentation-open-telemetry/actions/workflows/ci.yml)
A RabbitMQ client for ASP.NET Core 11 with Open Telemetry instrumentation so that events are properly traced and compatible with any distributed tracing system.

![Instrumented RabbitMQ in Jaeger](https://i.imgur.com/7TyJBVR.png)

## How to use

1. Start RabbitMQ in Docker:
```bash
docker run -d --hostname rabbitmq --name rabbitmq -p 15672:15672 -p 5672:5672 rabbitmq:3-management
```

2. Start Jaeger in Docker:
```bash
docker run -d --name jaeger -e COLLECTOR_ZIPKIN_HOST_PORT=9411 -e COLLECTOR_OTLP_ENABLED=true -p 4317:4317 -p 4318:4318 -p 5775:5775/udp -p 5778:5778 -p 6831:6831/udp -p 6832:6832/udp -p 14250:14250 -p 14268:14268 -p 14269:14269 -p 16686:16686 -p 9411:9411 jaegertracing/all-in-one:latest
```

3. Run the `InstrumentedRabbitMqDotNetClient.TestApplication`

4. Execut the GET method in the `api.http` file.

5. Open Jaeger: http://localhost:16686

6. In Service, select `RabbitMQTestApplication`

7. Click on `Find traces`.

8. Click on the trace `RabbitMQTestApplication: /publish`

### Register it in Program
1. In the `Program` class, add `AddRabbitMqInstrumentation()` to your existing OpenTelemetry code:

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

2. Afterwards, add the following line:
```csharp
builder.Services.AddRabbitMQ(serviceName);
```

### Create an event
1. Declare a `record` that inherits from `IEvent`.
```csharp
public record MyEvent : IEvent
{
    public string EventName => "my.event";
}
```
### Publish an event
1. Inject `IEventPublisher` in:

    1. A minimal api method:
        ```csharp
        async Task<string> Publish([FromServices] IEventPublisher eventPublisher, CancellationToken cancellationToken)
        {
            await eventPublisher.PublishAsync(new TestEvent(), cancellationToken);
            return $"Event Published at {DateTime.Now.ToLongDateString()} - {DateTime.Now.ToLongTimeString()}";
        }

        app.MapGet("/publish", Publish);
        ```
    2. a class:
        ```csharp
        public class MyClass
        {
            private readonly IEventPublisher _eventPublisher;

            public MyClass(IEventPublisher eventPublisher)
            {
                _eventPublisher = eventPublisher;
            }

            public async Task DoSomethingAsync()
            {
                await this._eventPublisher.PublishAsync(new MyEvent());
            }
        }
        ```

### Subscribe to an event
1. Create a class to inherit from `IEventSubscription<MyEvent>`:
```csharp
public class MyEventSubscription : IEventSubscription<MyEvent>
{
    public Task HandleEventAsync(MyEvent receivedEvent, string operationId)
    {
        // Your logic here.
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
5.x declared the queue as auto-deleted and without a dead-letter exchange. RabbitMQ refuses to declare an existing
queue with other settings (`PRECONDITION_FAILED`), so delete your app's queue once, with your app stopped, before
starting it with 6.0:
```bash
docker exec rabbitmq rabbitmqctl delete_queue <queue name>
```

## Instrumentation
The aporoach is based on my  repo [dotnet-rabbitmq-client-instrumentation-app-insights](https://github.com/JoanComasFdz/dotnet-rabbitmq-client-instrumentation-app-insights), where App Insights has been removed and Open Telemtry has been added.

Ultimately, it uses the same structure with all parts of the library calling the `RabbitMQDiagnosticSource` class. Is this class that has been updated to use ActivitySource and Activity in the correct way.

The work in this class is based on:
- https://www.mytechramblings.com/posts/getting-started-with-opentelemetry-and-dotnet-core/
- https://github.com/karlospn/opentelemetry-tracing-demo

### How it works
A [DiagnosticSource](https://github.com/dotnet/runtime/blob/main/src/libraries/System.Diagnostics.DiagnosticSource/src/DiagnosticSourceUsersGuide.md) is available in the `Instrumentation` folder and contains all the necessary code to instrument the calls to and from RabbitMQ.

The `EventPublisher` uses it to start the activity.

The `RabbitMQSubscriberHostedService` uses it to start processing the event and to to signal that the event processing has finished.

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
Looks like MassTransit is using a different approach, so its worth exploring:
- https://masstransit-project.com/advanced/monitoring/diagnostic-source.html
- https://github.com/alexeyzimarev/ndc-2020-talk-tracetrace/
- [![OpenMetrics, OpenTracing, OpenTelemetry - are we there yet? - Alexey Zimarev - NDC Oslo 2020](https://img.youtube.com/vi/0vl-4OhPyQY/0.jpg)](https://www.youtube.com/watch?v=0vl-4OhPyQY)

### Features
- [x] Upgrade to .NET8.
- [x] Upgrade to .NET 11.
- [x] Upgrade to RabbitMQ.Client 7 (fully async API, `IEventPublisher.PublishAsync`).
- [x] End-to-end tests with Testcontainers.
- [x] Reuse same connection in both publishing and subscribing.
- [ ] Rename to `JoanComasFdz.RabbitMQ`.
- [ ] Allow publishing to different exchanges.
- [ ] IEvent should follow cloud standard events.