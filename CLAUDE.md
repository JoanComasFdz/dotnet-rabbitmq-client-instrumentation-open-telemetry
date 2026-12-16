<!-- Written to docs/ai/claude-md-guidelines.md; .claude/rules/claude-md.md loads it whenever a CLAUDE.md is opened. -->

## Commands

- Build: `dotnet build InstrumentedRabbitMqDotNetClient.sln`
- All tests (Docker must be running; they start RabbitMQ, Jaeger and the TestApplication in containers): `dotnet test --project tests/InstrumentedRabbitMqDotNetClient.E2E`
- Tests that need no Docker: `dotnet test --project tests/InstrumentedRabbitMqDotNetClient.E2E --filter-class "*ScenarioShapeTests"`
- One test: add `--filter-method "*<MethodName>"`.
- `dotnet test` takes `--project`, not a positional path: `global.json` opts into Microsoft.Testing.Platform (xunit v3).
- When Docker Hub rate-limits pulls, set `TESTCONTAINERS_HUB_IMAGE_NAME_PREFIX=mirror.gcr.io` (CI always does).
- Run the sample app: `dotnet run --project InstrumentedRabbitMqDotNetClient.TestApplication`, then `GET http://localhost:5000/publish`. It needs RabbitMQ on localhost:5672 as guest/guest: `docker run -d --name rabbitmq -p 5672:5672 -p 15672:15672 rabbitmq:4-management`.

## Conventions

- Tracing changes go in `InstrumentedRabbitMqDotNetClient/Instrumentation/RabbitMQDiagnosticSource.cs`; the publisher and the subscriber only call it.
- Serialize events with Newtonsoft.Json, not System.Text.Json.
- RabbitMQ.Client 7 is async-only: keep the library async end to end, with no blocking wrappers (`.GetAwaiter().GetResult()`, `.Result`, `.Wait()`).
- The library treats warnings as errors, with every CA analyzer and nullable reference types on. Log through the `[LoggerMessage]` methods in `InstrumentedRabbitMqDotNetClient/Logging/Log.cs`, never `_logger.Log…` directly.
- Open every PR against `main`. Stacked PRs here were merged into each other's branches instead of `main`.

## Gotchas

- `AddRabbitMQ(queueName)` reads `RABBITMQ_HOST`, `RABBITMQ_EXCHANGE`, `RABBITMQ_USER` and `RABBITMQ_PASSWORD` from environment variables, not configuration, and throws at startup if one is missing. The TestApplication gets them from `Properties/launchSettings.json`.
- Subscriptions (`IEventSubscription<TEvent>`) are found by reflection in the entry assembly only: handlers in other assemblies are never registered, and the app can't be hosted inside a test process.
- An event type needs a public parameterless constructor: the subscription factory instantiates it to read `EventName`, the routing key.
- A message whose handler throws is rejected into `<queue>.dead-letter`, not retried. An app's queue declared by an earlier version (auto-delete, no dead-letter) must be deleted once before the app starts.
