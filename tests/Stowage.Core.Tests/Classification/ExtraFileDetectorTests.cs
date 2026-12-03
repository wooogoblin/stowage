using Stowage.Core.Classification;

namespace Stowage.Core.Tests.Classification {
    [TestFixture]
    public class ExtraFileDetectorTests {
        [TestCase("Dune.2021.BluRay/sample.mkv")]
        [TestCase("Dune.2021.BluRay/Dune.2021.sample.mkv")]
        [TestCase("Dune.2021.BluRay/Dune-Sample.mkv")]
        [TestCase("Dune.2021.BluRay/Sample/clip.mkv")]
        [TestCase("Dune.2021.BluRay/Samples/clip.mkv")]
        [TestCase("Dune.2021.BluRay/Trailer.mp4")]
        [TestCase("Dune.2021.BluRay/Dune.Trailers.mkv")]
        [TestCase("dune.2021.sample.mkv")]
        [TestCase("Dune.Trailer.mkv")]
        [TestCase("group-movie-sample.mkv")]
        [TestCase("Sample/dune.mkv")]
        [TestCase("Dune.2021.BluRay/Dune.2021.nfo")]
        [TestCase("Dune.2021.BluRay/RELEASE.TXT")]
        [TestCase("Dune.2021.BluRay/dune.sfv")]
        [TestCase("Dune.2021.BluRay/dune.diz")]
        [TestCase("Dune.2021.BluRay/Torrent downloaded from site.url")]
        [TestCase("Dune.2021.BluRay/poster.jpg")]
        [TestCase("Dune.2021.BluRay/cover.PNG")]
        public void IsExtra_ExtraFile_ReturnsTrue_Test(string path) {
            Assert.That(ExtraFileDetector.IsExtra(path), Is.True);
        }

        [TestCase("Dune.2021.BluRay/Dune.2021.BluRay.mkv")]
        [TestCase("Dune.2021.BluRay/Dune.2021.ru.srt")]
        [TestCase("Dune.2021.BluRay/Sampler.mkv")]
        [TestCase("Trailer.Park.Boys.S01E01.mkv")]
        [TestCase("Sample.People.2024.1080p.mkv")]
        [TestCase("Mass.Effect/Mass.Effect.mkv")]
        [TestCase("Trailer Park Boys/Show.S01E01.mkv")]
        [TestCase("Severance.S02E03.1080p.WEB-DL.mkv")]
        [TestCase("Music/01.In.the.Flesh.flac")]
        public void IsExtra_RegularFile_ReturnsFalse_Test(string path) {
            Assert.That(ExtraFileDetector.IsExtra(path), Is.False);
        }
    }
}
