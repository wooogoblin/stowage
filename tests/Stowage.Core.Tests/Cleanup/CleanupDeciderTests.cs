using Stowage.Core.Cleanup;
using Stowage.Core.Placements;
using Stowage.Core.Settings;
using Stowage.Core.Torrents;

namespace Stowage.Core.Tests.Cleanup {
    [TestFixture]
    public class CleanupDeciderTests {
        static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

        static Placement HardlinkPlacement() {
            return new Placement { Action = FileAction.Hardlink };
        }

        static TorrentDto Torrent(double ratio, TimeSpan? doneAgo) {
            return TorrentBuilder.Create("Severance.S02E03.1080p.WEB-DL")
                .WithRatio(ratio)
                .DoneAt(doneAgo == null ? null : Now - doneAgo.Value)
                .Build();
        }

        [Test]
        public void IsDue_MoveAction_ReturnsTrueEvenWhenNever_Test() {
            Placement placement = new() { Action = FileAction.Move };

            bool due = CleanupDecider.IsDue(
                placement,
                Torrent(0, TimeSpan.Zero),
                new CleanupPolicy(CleanupKind.Never, null, null),
                Now);

            Assert.That(due, Is.True);
        }

        [Test]
        public void IsDue_Immediately_ReturnsTrue_Test() {
            bool due = CleanupDecider.IsDue(
                HardlinkPlacement(),
                Torrent(0, TimeSpan.Zero),
                new CleanupPolicy(CleanupKind.Immediately, null, null),
                Now);

            Assert.That(due, Is.True);
        }

        [Test]
        public void IsDue_Never_ReturnsFalseEvenWithThresholds_Test() {
            bool due = CleanupDecider.IsDue(
                HardlinkPlacement(),
                Torrent(10, TimeSpan.FromDays(100)),
                new CleanupPolicy(CleanupKind.Never, 1, 1),
                Now);

            Assert.That(due, Is.False);
        }

        [TestCase(2.0, true)]
        [TestCase(1.5, true)]
        [TestCase(1.49, false)]
        public void IsDue_AfterThresholdByRatio_ComparesRatio_Test(double ratio, bool expected) {
            bool due = CleanupDecider.IsDue(
                HardlinkPlacement(),
                Torrent(ratio, TimeSpan.FromDays(1)),
                new CleanupPolicy(CleanupKind.AfterThreshold, null, 1.5),
                Now);

            Assert.That(due, Is.EqualTo(expected));
        }

        [TestCase(8, true)]
        [TestCase(7, true)]
        [TestCase(6, false)]
        public void IsDue_AfterThresholdBySeedDays_ComparesDaysSinceDone_Test(int days, bool expected) {
            bool due = CleanupDecider.IsDue(
                HardlinkPlacement(),
                Torrent(0.1, TimeSpan.FromDays(days)),
                new CleanupPolicy(CleanupKind.AfterThreshold, 7, null),
                Now);

            Assert.That(due, Is.EqualTo(expected));
        }

        [TestCase(2.0, 1, true)]
        [TestCase(0.5, 8, true)]
        [TestCase(0.5, 1, false)]
        [TestCase(2.0, 8, true)]
        public void IsDue_AfterThresholdWithBothThresholds_RequiresEither_Test(double ratio, int days, bool expected) {
            bool due = CleanupDecider.IsDue(
                HardlinkPlacement(),
                Torrent(ratio, TimeSpan.FromDays(days)),
                new CleanupPolicy(CleanupKind.AfterThreshold, 7, 1.5),
                Now);

            Assert.That(due, Is.EqualTo(expected));
        }

        [Test]
        public void IsDue_AfterThresholdWithoutDoneAt_IgnoresSeedDays_Test() {
            bool due = CleanupDecider.IsDue(
                HardlinkPlacement(),
                Torrent(0.1, null),
                new CleanupPolicy(CleanupKind.AfterThreshold, 7, null),
                Now);

            Assert.That(due, Is.False);
        }

        [Test]
        public void IsDue_AfterThresholdWithZeroThresholds_ReturnsFalse_Test() {
            bool due = CleanupDecider.IsDue(
                HardlinkPlacement(),
                Torrent(5, TimeSpan.FromDays(30)),
                new CleanupPolicy(CleanupKind.AfterThreshold, 0, 0),
                Now);

            Assert.That(due, Is.False);
        }
    }
}
