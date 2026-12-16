using System.Runtime.CompilerServices;
using InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Containers;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure;

/// <summary>
/// A scenario: plays once, against every component running in containers (BaseE2E). Skipped when no Docker engine
/// answers.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class PlayAgainstContainersAttribute : FactAttribute
{
    public PlayAgainstContainersAttribute(
        [CallerFilePath] string? sourceFilePath = null,
        [CallerLineNumber] int sourceLineNumber = -1)
        : base(sourceFilePath, sourceLineNumber)
    {
        SkipUnless = nameof(DockerEngine.IsAvailable);
        SkipType = typeof(DockerEngine);
        Skip = "No Docker engine answers: the scenarios run their components in containers.";
    }
}
