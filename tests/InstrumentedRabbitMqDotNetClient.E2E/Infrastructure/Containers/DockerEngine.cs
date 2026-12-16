using DotNet.Testcontainers.Configurations;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Containers;

/// <summary>Whether a Docker engine answers: the scenarios need one to run their components in containers.</summary>
public static class DockerEngine
{
    private static readonly Lazy<bool> Answers = new(Discover);

    public static bool IsAvailable => Answers.Value;

    // Testcontainers looks for an engine (DOCKER_HOST, the Docker socket, ~/.testcontainers.properties...) and keeps
    // the first that answers; it has none when nothing answers.
    private static bool Discover()
    {
        try
        {
            return TestcontainersSettings.OS.DockerEndpointAuthConfig is not null;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
