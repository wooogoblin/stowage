using Stowage.Core.Placements;
using Stowage.Core.Processing;

namespace Stowage.Core.Tests.Processing {
    [TestFixture]
    public class PlacementCommandQueueTests {
        static readonly Guid FirstId = new("0f6d2c1e-6b0a-4a38-9a43-3d0b1c0d1a01");
        static readonly Guid SecondId = new("0f6d2c1e-6b0a-4a38-9a43-3d0b1c0d1a02");
        static readonly TimeSpan Generous = TimeSpan.FromSeconds(10);

        [Test]
        public void Enqueue_SecondCommandForSamePlacement_ReplacesFirst_Test() {
            PlacementCommandQueue queue = new();
            queue.Enqueue(new PlacementCommand(FirstId, PlacementCommandKind.Approve, null));
            queue.Enqueue(new PlacementCommand(FirstId, PlacementCommandKind.Ignore, null));

            Assert.That(queue.FindQueued(FirstId), Is.EqualTo(PlacementCommandKind.Ignore));
            Assert.That(
                queue.DequeueAll(),
                Is.EqualTo(new[] { new PlacementCommand(FirstId, PlacementCommandKind.Ignore, null) }));
        }

        [Test]
        public void DequeueAll_SeveralPlacements_ReturnsInEnqueueOrderAndClears_Test() {
            PlacementCommandQueue queue = new();
            Guid categoryId = new("5c2a3b44-77aa-4d9c-8f10-0a1b2c3d4e5f");
            queue.Enqueue(new PlacementCommand(SecondId, PlacementCommandKind.AssignCategory, categoryId));
            queue.Enqueue(new PlacementCommand(FirstId, PlacementCommandKind.Approve, null));

            IReadOnlyList<PlacementCommand> commands = queue.DequeueAll();

            Assert.That(
                commands,
                Is.EqualTo(new[] {
                    new PlacementCommand(SecondId, PlacementCommandKind.AssignCategory, categoryId),
                    new PlacementCommand(FirstId, PlacementCommandKind.Approve, null)
                }));
            Assert.That(queue.DequeueAll(), Is.Empty);
            Assert.That(queue.FindQueued(FirstId), Is.Null);
        }

        [Test]
        public void FindQueued_NothingQueued_ReturnsNull_Test() {
            Assert.That(new PlacementCommandQueue().FindQueued(FirstId), Is.Null);
        }

        [Test]
        public async Task WaitAsync_NothingHappens_ReturnsAfterTimeout_Test() {
            PlacementCommandQueue queue = new();

            await queue.WaitAsync(TimeSpan.FromMilliseconds(50), CancellationToken.None);

            Assert.That(queue.DequeueAll(), Is.Empty);
        }

        [Test]
        public async Task WaitAsync_CommandEnqueuedWhileWaiting_WakesUp_Test() {
            PlacementCommandQueue queue = new();
            Task wait = queue.WaitAsync(Generous, CancellationToken.None);
            Assert.That(wait.IsCompleted, Is.False);

            queue.Enqueue(new PlacementCommand(FirstId, PlacementCommandKind.Approve, null));

            await wait.WaitAsync(Generous);
            Assert.That(wait.IsCompletedSuccessfully, Is.True);
        }

        [Test]
        public async Task WaitAsync_ScanRequestedWhileWaiting_WakesUp_Test() {
            PlacementCommandQueue queue = new();
            Task wait = queue.WaitAsync(Generous, CancellationToken.None);

            queue.RequestScan();

            await wait.WaitAsync(Generous);
            Assert.That(wait.IsCompletedSuccessfully, Is.True);
        }

        [Test]
        public async Task WaitAsync_CommandEnqueuedBeforeWaiting_ReturnsImmediatelyOnce_Test() {
            PlacementCommandQueue queue = new();
            queue.Enqueue(new PlacementCommand(FirstId, PlacementCommandKind.Approve, null));

            await queue.WaitAsync(Generous, CancellationToken.None).WaitAsync(Generous);
            Task second = queue.WaitAsync(TimeSpan.FromMilliseconds(100), CancellationToken.None);

            Assert.That(second.IsCompleted, Is.False);
            await second;
        }

        [Test]
        public void WaitAsync_Cancelled_ThrowsOperationCanceled_Test() {
            PlacementCommandQueue queue = new();
            using CancellationTokenSource cancellation = new();
            Task wait = queue.WaitAsync(Generous, cancellation.Token);

            cancellation.Cancel();

            Assert.CatchAsync<OperationCanceledException>(() => wait);
        }
    }
}
