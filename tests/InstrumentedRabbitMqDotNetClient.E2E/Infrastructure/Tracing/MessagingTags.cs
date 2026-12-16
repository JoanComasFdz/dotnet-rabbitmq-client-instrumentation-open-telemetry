namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Tracing;

/// <summary>
/// How a RabbitMQ span is named and tagged, as Jaeger shows it: what OpenTelemetry's semantic conventions for RabbitMQ
/// (v1.46.0) say a producer or consumer span carries. A tag the span lacks is <c>null</c>.
/// </summary>
public sealed record MessagingTags(
    string SpanName,
    string Kind,
    string? SystemName,
    string? OperationType,
    string? OperationName,
    string? DestinationName,
    string? RoutingKey,
    string? DeliveryTag,
    string? ServerAddress,
    string? ServerPort);
