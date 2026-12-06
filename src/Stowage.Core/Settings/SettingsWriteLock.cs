namespace Stowage.Core.Settings {
    public sealed class SettingsWriteLock : IDisposable {
        readonly SemaphoreSlim semaphore = new(1, 1);

        public async Task<T> RunAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken) {
            await semaphore.WaitAsync(cancellationToken);
            try {
                return await action();
            } finally {
                semaphore.Release();
            }
        }

        public void Dispose() {
            semaphore.Dispose();
        }
    }
}
