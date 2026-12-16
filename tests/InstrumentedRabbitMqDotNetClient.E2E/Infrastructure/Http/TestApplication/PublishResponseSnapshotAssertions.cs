using System.Net;
using JoanComasFdz.AssertingThat;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Http.TestApplication;

public static class PublishResponseSnapshotAssertions
{
    // The text the TestApplication composes around the time it published.
    private const string Published = "Event Published at ";

    /// <summary>The endpoint answered that it published the event.</summary>
    public static AssertingThat<PublishResponseSnapshot> ConfirmsThePublish(this AssertingThat<PublishResponseSnapshot> assertingThat)
    {
        var response = assertingThat.InstanceToAssert;
        Assert.True(
            response.StatusCode == HttpStatusCode.OK && response.Shown.StartsWith(Published, StringComparison.Ordinal),
            $"{response.Endpoint.ToShownText()} answers {(int)response.StatusCode} \"{response.Shown}\", but 200 \"{Published}…\" was expected.");
        return assertingThat;
    }
}
