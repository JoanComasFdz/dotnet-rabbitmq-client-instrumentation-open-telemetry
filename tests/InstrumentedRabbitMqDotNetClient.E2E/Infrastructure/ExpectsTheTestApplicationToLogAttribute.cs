namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure;

/// <summary>
/// An error or critical entry the scenario makes the TestApplication log on purpose (a handler that throws), which
/// BaseE2E then doesn't fail it for. Matches every entry that contains the text.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class ExpectsTheTestApplicationToLogAttribute(string failure) : Attribute
{
    public string Failure { get; } = failure;
}
