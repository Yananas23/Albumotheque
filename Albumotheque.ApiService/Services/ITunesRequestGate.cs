namespace Albumotheque.ApiService.Services;

public sealed class ITunesRequestGate : IDisposable
{
    private readonly SemaphoreSlim semaphore = new(1, 1);
    private readonly TimeSpan minimumInterval;
    private DateTimeOffset nextRequestAt;

    public ITunesRequestGate() : this(TimeSpan.FromSeconds(3))
    {
    }

    public ITunesRequestGate(TimeSpan minimumInterval)
    {
        this.minimumInterval = minimumInterval;
    }

    public async Task<T> SendAsync<T>(
        Func<CancellationToken, Task<T>> request,
        CancellationToken cancellationToken)
    {
        await semaphore.WaitAsync(cancellationToken);
        try
        {
            var delay = nextRequestAt - DateTimeOffset.UtcNow;
            if (delay > TimeSpan.Zero)
            {
                await Task.Delay(delay, cancellationToken);
            }

            nextRequestAt = DateTimeOffset.UtcNow + minimumInterval;
            return await request(cancellationToken);
        }
        finally
        {
            semaphore.Release();
        }
    }

    public void Dispose() => semaphore.Dispose();
}
