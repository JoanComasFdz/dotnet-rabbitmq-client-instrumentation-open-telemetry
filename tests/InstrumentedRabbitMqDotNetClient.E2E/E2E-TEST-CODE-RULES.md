# End-to-end test code rules (binding)

These rules are binding for `tests/InstrumentedRabbitMqDotNetClient.E2E`. They are baconreader-morphe-patches'
[E2E-TEST-CODE-RULES.md](https://github.com/JoanComasFdz/baconreader-morphe-patches/blob/main/tests/BaconReader.E2E/E2E-TEST-CODE-RULES.md),
translated from Appium and an app on a phone to HTTP and services in containers:

| There | Here |
|---|---|
| The phone, its screens and dialogs (`Phone.BaconReader.Main.Toolbar`) | The APIs and their endpoints (`Api.TestApplication.Publish`) |
| The fake Reddit, which records what the app sent | Jaeger, which shows the trace of what the system did (`Jaeger.Trace`), and RabbitMQ's queues (`RabbitMq`) |
| A patched app, installed fresh per scenario | Every component in a container, started once per run; a fresh trace per scenario |
| `[Theory, PlayOnPhone]` with a `Screen` | `[PlayAgainstContainers]` |
| Unhandled requests to the fake Reddit fail the scenario | Errors the TestApplication logged during the scenario fail it |

**Gherkin is deferred.** The rules about a Gherkin (`[TestDescription]`, a method named after a `Scenario:` title, the
recording's Gherkin marks, `ScenarioStepsTests`) don't apply yet. A scenario is still written as one: a `// Given`,
then a `// When` and a `// Then` for each round, in the words of the system it plays against.

## A full example

```csharp
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Http.TestApplication;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Tracing;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Vocabulary;
using JoanComasFdz.AssertingThat;

namespace InstrumentedRabbitMqDotNetClient.E2E.Scenarios.Publishing;

/// <summary>"GET /publish": the TestApplication publishes "test.event"; its subscription publishes "test.event.two".</summary>
public sealed class PublishTests : BaseE2E
{
    [PlayAgainstContainers]
    public async Task PublishingAnEventTracesTheRequestBothEventsAndTheirHandlersInOneTrace()
    {
        // When
        await Api.TestApplication.Publish.GetAsync();

        // Then
        var response = await Api.TestApplication.Publish.ReadAsync();
        Asserting.That(response).ConfirmsThePublish();

        // When
        // The last span to end: Test2Subscription handles "test.event.two" after TestSubscription published it.
        await Jaeger.Trace.WaitUntilShowsAsync(new Span.Processed(new Event.TestEventTwo()));

        // Then
        var trace = await Jaeger.Trace.ReadAsync();
        // The trace context travels in the messages' headers: each process span is the child of the send before it.
        Asserting.That(trace)
            .ShowsTheChain(
                new Span.Request(new Endpoint.Publish()),
                new Span.Sent(new Event.TestEvent()),
                new Span.Processed(new Event.TestEvent()),
                new Span.Sent(new Event.TestEventTwo()),
                new Span.Processed(new Event.TestEventTwo()))
            .IsAllFrom(new Service.TestApplication())
            .HasNoFailedSpans();
    }
}
```

## a. Test shape

- A class is `public sealed class <Topic>Tests : BaseE2E`, in a folder of its own under its domain folder (rule g).
- A scenario is one method: `public async Task`, no parameters, `[PlayAgainstContainers]`. It plays once, against every
  component in its container.
- Its name says what the system does, in its own words, each word capitalized:
  `PublishingAnEventTracesTheRequestBothEventsAndTheirHandlersInOneTrace`.
- The body is `// Given` at most once, then a `// When` and a `// Then` for each round, in order. It calls only `Api`,
  `Jaeger`, `RabbitMq`, `Containers` and `Asserting.That`: no `HttpClient`, no URLs, no Testcontainers, no JSON, no `Assert.*`, no delays.
- Strings appear only for text the system composes around names and numbers (a message's body, a response's text).
- `ScenarioShapeTests` (`dotnet test`, no Docker needed) fails a scenario class that isn't public, sealed and named
  `…Tests`, isn't in `Scenarios/<Domain>/<Topic>/<Topic>Tests.cs` with the namespace `….Scenarios.<Domain>`, has a
  method that isn't a parameterless `Task` with `[PlayAgainstContainers]`, whose source uses what only
  `Infrastructure/` may, or whose body isn't `// Given`? then `// When`, `// Then` rounds.

## b. BaseE2E

`Infrastructure/BaseE2E.cs` owns everything that isn't the scenario:
- **the skip:** a scenario is skipped when no Docker engine answers (`Containers/DockerEngine`);
- **the components** (`Containers/Components`, an assembly fixture): one Docker network, and on it, each in its own
  container, started once per run by the first scenario:
  - RabbitMQ (`rabbitmq:4.4-management`), as `rabbitmq`;
  - Jaeger (`jaegertracing/jaeger`), as `jaeger`, receiving OTLP over HTTP;
  - the TestApplication, from its build output (the E2E project builds it and copies it to `TestApplication/`), on
    `mcr.microsoft.com/dotnet/aspnet:11.0`, configured by its environment variables to reach the other two. It is ready
    when it logs that every subscription is bound.

  It runs in a container, never in the test process: the library finds the subscriptions in the entry assembly, and
  that is what production runs;
- **a fresh trace per scenario** (`TraceContext`): every request and message the scenario sends carries it in
  `traceparent`, so everything the system does for the scenario is in that one trace, which is the only one its
  `Jaeger` reads, and its `RabbitMq` shows only the queued messages that carry it. That is what isolates the scenarios
  from one another on shared components;
- **after the scenario**, the TestApplication started again if the scenario left it stopped;
- **after the scenario**, a failure listing every error or critical entry the TestApplication logged while it played
  (`Containers/TestApplicationLog`): a handler that threw fails the scenario even when what it checks passed. A
  scenario that makes the app fail on purpose names what it expects logged:
  `[ExpectsTheTestApplicationToLog("Error executing event handler 'FailingSubscription'")]`;
- the `Api`, `Jaeger`, `RabbitMq` and `Containers` properties.

A scenario never repeats any of that.

## c. Api, Jaeger, RabbitMq and Containers

`Infrastructure/Http/` models the APIs as a client calls them; `Infrastructure/Tracing/` models Jaeger as someone
reading the scenario's trace in it sees it; `Infrastructure/Broker/` models RabbitMQ as an operator sees it in its
management UI; `Containers` stops and starts a component's container, as a deploy or a crash would.
- **`Api`**: one property per service (`Api.TestApplication`), one class per endpoint, named as the service maps it
  (`GET /publish` → `Api.TestApplication.Publish`, `PublishEndpoint`).
- **`Jaeger.Trace`**: the scenario's trace.
- **`RabbitMq`**: the TestApplication's exchange (`RabbitMq.Exchange.PublishAsync(event)`, as another service would
  publish) and queues (`RabbitMq.DeadLetterQueue`).
- **`Containers.TestApplication`**: `StopAsync()`, `StartAsync()` (which waits until the app consumes again).
- Every member goes over the network, so every member is async with an `Async` suffix:
  - **Act**, by the HTTP verb: `GetAsync()`, `PostAsync(…)`…;
  - **Wait**: `WaitUntil<what is expected>Async` (`Jaeger.Trace.WaitUntilShowsAsync(span)`), always for something a
    reader would see; it reads again until it shows, or fails after 60 s saying what it showed instead (`Waiting`);
  - **Read**: `ReadAsync()` returns an immutable record snapshot (`PublishResponseSnapshot`, `TraceSnapshot`), never
    the raw HTTP response or JSON: vocabulary values (rule e) where it shows one kind of thing.
- Every request goes through `Requests`, never straight to an `HttpClient`: it carries the scenario's trace.
- Paths and JSON are private to their class: `TestApplicationApi` knows `/publish`, `JaegerQuery` knows Jaeger's
  query API, `ManagementApi` knows RabbitMQ's.
- Snapshots don't retry: a scenario waits for what it expects before it reads.

## d. Assertions

- Each snapshot record has its own static `<Type>Assertions` class next to it (`TraceSnapshotAssertions` next to
  `TraceSnapshot.cs`), with extension methods on `AssertingThat<T>` in the system's language:
  `ConfirmsThePublish()`, `ShowsTheChain(…)`, `IsAllFrom(…)`; never `StatusCodeIs(…)`.
- A "must not be there" check has its own assertion: `HasNoFailedSpans()`.
- They return the `AssertingThat<T>` for chaining, use xunit's `Assert` inside, and their message says what the system
  shows against what was expected: the trace as a tree, then "but the chain … was expected."
- Read and assert on separate lines.

## e. Vocabulary

- `Infrastructure/Vocabulary/` holds one Dunet union per kind of thing a scenario names (an endpoint, an event, a
  service, a span), one file per kind, each with one function from a case to what the system shows (`ToShownText`):
  the only place those strings live. The reverse (`Read`) is derived from it.
- Every union has an `Unlisted(string Shown)` case: what the system shows that no case names yet, so a failing
  assertion names it as shown.
- A case is added when a scenario needs it; no up-front lists.

## f. Isolation

A scenario never depends on another scenario or on what ran before it: the components are shared, but each scenario
reads only its own trace. Scenarios run one after another (`xunit.runner.json`), so the TestApplication's log during a
scenario is that scenario's alone.

## g. Adding a test

1. Find its **domain folder** under `Scenarios/`: the area of the system it plays (`Publishing`, `Subscribing`…).
2. Its **class** is the topic's, `<Topic>Tests.cs` (`PublishTests.cs`), in a folder of its own named for the class
   without `Tests` (`Scenarios/Publishing/Publish/PublishTests.cs`). Its namespace stays the domain folder's
   (`InstrumentedRabbitMqDotNetClient.E2E.Scenarios.Publishing`).
3. Write the scenario (rules a–f).
4. Grow `Infrastructure/` only by what this scenario needs: the endpoint members, vocabulary cases and assertions it
   calls.
5. Run `dotnet test --project tests/InstrumentedRabbitMqDotNetClient.E2E` (README, "End-to-end tests").
