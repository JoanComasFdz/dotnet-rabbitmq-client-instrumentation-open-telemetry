using JoanComasFdz.AssertingThat;

namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure.Containers;

public static class TestApplicationLogSnapshotAssertions
{
    /// <summary>No log entry shows an event's body: its content stays out of the logs, at every level.</summary>
    public static AssertingThat<TestApplicationLogSnapshot> ShowsNoMessageBodies(this AssertingThat<TestApplicationLogSnapshot> assertingThat)
    {
        var log = assertingThat.InstanceToAssert;
        Assert.True(
            log.LinesShowingAMessageBody.Count == 0,
            $"The TestApplication's log shows message bodies:{Environment.NewLine}{string.Join(Environment.NewLine, log.LinesShowingAMessageBody)}{Environment.NewLine}but none was expected.");
        return assertingThat;
    }
}
