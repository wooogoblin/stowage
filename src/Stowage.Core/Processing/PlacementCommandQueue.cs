using Stowage.Core.Placements;

namespace Stowage.Core.Processing {
    public class PlacementCommandQueue {
        readonly object syncRoot = new();
        readonly List<PlacementCommand> queued = [];
        TaskCompletionSource? wakeSource;
        bool signaled;

        public void Enqueue(PlacementCommand command) {
            lock(syncRoot) {
                int index = queued.FindIndex(c => c.PlacementId == command.PlacementId);
                if(index >= 0) {
                    queued[index] = command;
                } else {
                    queued.Add(command);
                }

                Signal();
            }
        }

        public IReadOnlyList<PlacementCommand> DequeueAll() {
            lock(syncRoot) {
                List<PlacementCommand> commands = [.. queued];
                queued.Clear();
                return commands;
            }
        }

        public PlacementCommandKind? FindQueued(Guid placementId) {
            lock(syncRoot) {
                return queued.FirstOrDefault(c => c.PlacementId == placementId)?.Kind;
            }
        }

        public void RequestScan() {
            lock(syncRoot) {
                Signal();
            }
        }

        public async Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken) {
            Task wake;
            lock(syncRoot) {
                if(signaled) {
                    signaled = false;
                    return;
                }

                wakeSource = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                wake = wakeSource.Task;
            }

            try {
                await wake.WaitAsync(timeout, cancellationToken);
            } catch(TimeoutException) {
            } finally {
                lock(syncRoot) {
                    wakeSource = null;
                    signaled = false;
                }
            }
        }

        void Signal() {
            if(wakeSource != null) {
                wakeSource.TrySetResult();
            } else {
                signaled = true;
            }
        }
    }
}
