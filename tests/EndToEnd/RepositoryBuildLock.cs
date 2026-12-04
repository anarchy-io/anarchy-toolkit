namespace Anarchy.Toolkit.Tests.EndToEnd;

/// <summary>
/// Serializes the builds of generated solutions that reference this repository's projects: parallel builds of the same
/// project write the same outputs and fail on locked files. Running the built applications stays parallel.
/// </summary>
internal static class RepositoryBuildLock
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public static async Task<IDisposable> AcquireAsync(CancellationToken cancellationToken)
    {
        await Gate.WaitAsync(cancellationToken);
        return new Release();
    }

    private sealed class Release : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                Gate.Release();
            }
        }
    }
}
