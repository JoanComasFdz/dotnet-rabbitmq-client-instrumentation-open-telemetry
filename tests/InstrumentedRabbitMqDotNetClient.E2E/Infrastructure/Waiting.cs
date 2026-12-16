namespace InstrumentedRabbitMqDotNetClient.E2E.Infrastructure;

/// <summary>Waits for what a scenario expects to see, reading again until it shows or the time is up.</summary>
internal static class Waiting
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(500);

    public static async Task UntilAsync<T>(
        Func<CancellationToken, Task<T>> readAsync,
        Func<T, bool> shows,
        string expected,
        Func<T, string> describe)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var until = DateTime.UtcNow + DefaultTimeout;
        T last;
        do
        {
            last = await readAsync(cancellationToken);
            if (shows(last))
            {
                return;
            }

            await Task.Delay(Interval, cancellationToken);
        }
        while (DateTime.UtcNow < until);

        throw new TimeoutException(
            $"Waited {DefaultTimeout.TotalSeconds:0} s for {expected}, but it shows: {describe(last)}");
    }
}
