using System.Diagnostics;

namespace Albumotheque.ApiService.Services;

public sealed class MusicBrainzRequestGate : IDisposable
{
    private readonly SemaphoreSlim semaphore = new(1, 1);
    private long lastRequestTimestamp;

    public async Task<T> SendAsync<T>(
        Func<CancellationToken, Task<T>> sendAsync,
        CancellationToken cancellationToken)
    {
        await semaphore.WaitAsync(cancellationToken);
        try
        {
            if (lastRequestTimestamp != 0)
            {
                var elapsed = Stopwatch.GetElapsedTime(lastRequestTimestamp);
                var remaining = TimeSpan.FromSeconds(1) - elapsed;
                if (remaining > TimeSpan.Zero)
                {
                    await Task.Delay(remaining, cancellationToken);
                }
            }

            lastRequestTimestamp = Stopwatch.GetTimestamp();
            return await sendAsync(cancellationToken);
        }
        finally
        {
            semaphore.Release();
        }
    }

    public void Dispose() => semaphore.Dispose();
}

public sealed class MusicBrainzUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);
