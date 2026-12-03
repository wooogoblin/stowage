using Stowage.Core.Torrents;

namespace Stowage.Core.Tests.Torrents {
    [TestFixture]
    public class TorrentDtoTests {
        static TorrentBuilder Episode() {
            return TorrentBuilder.Create("Severance.S02E03.1080p.WEB-DL")
                .WithFile("Severance.S02E03.1080p.WEB-DL.mkv", 2 * TorrentBuilder.GiB);
        }

        [TestCase(TorrentStatus.Stopped, true)]
        [TestCase(TorrentStatus.QueuedToVerify, false)]
        [TestCase(TorrentStatus.Verifying, false)]
        [TestCase(TorrentStatus.QueuedToDownload, false)]
        [TestCase(TorrentStatus.Downloading, false)]
        [TestCase(TorrentStatus.QueuedToSeed, true)]
        [TestCase(TorrentStatus.Seeding, true)]
        public void IsComplete_ByStatus_ReturnsExpected_Test(TorrentStatus status, bool expected) {
            TorrentDto torrent = Episode().WithStatus(status).Build();

            Assert.That(torrent.IsComplete, Is.EqualTo(expected));
        }

        [Test]
        public void IsComplete_AllWantedFilesDone_ReturnsTrue_Test() {
            Assert.That(Episode().Build().IsComplete, Is.True);
        }

        [Test]
        public void IsComplete_PercentDoneBelowOne_ReturnsFalse_Test() {
            Assert.That(Episode().WithPercentDone(0.99).Build().IsComplete, Is.False);
        }

        [Test]
        public void IsComplete_MetadataIncomplete_ReturnsFalse_Test() {
            Assert.That(Episode().WithMetadata(0.5).Build().IsComplete, Is.False);
        }

        [Test]
        public void IsComplete_NoFiles_ReturnsFalse_Test() {
            Assert.That(TorrentBuilder.Create("Magnet.Without.Metadata").Build().IsComplete, Is.False);
        }

        [Test]
        public void IsComplete_OnlyUnwantedFiles_ReturnsFalse_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Dune.2021.2160p.UHD.BluRay")
                .WithFile("Dune.2021.2160p.UHD.BluRay.mkv", 60 * TorrentBuilder.GiB, wanted: false)
                .Build();

            Assert.That(torrent.IsComplete, Is.False);
        }

        [Test]
        public void IsComplete_WantedFileIncomplete_ReturnsFalse_Test() {
            TorrentDto torrent = Episode()
                .WithFile("Severance.S02E03.1080p.WEB-DL.ru.srt", 90_000, bytesCompleted: 45_000)
                .Build();

            Assert.That(torrent.IsComplete, Is.False);
        }

        [Test]
        public void IsComplete_UnwantedFileIncomplete_ReturnsTrue_Test() {
            TorrentDto torrent = Episode()
                .WithFile("Sample/sample.mkv", 70 * TorrentBuilder.MiB, wanted: false, bytesCompleted: 0)
                .Build();

            Assert.That(torrent.IsComplete, Is.True);
        }
    }
}
