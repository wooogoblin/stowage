using Stowage.Core.Planning;
using Stowage.Core.Settings;

namespace Stowage.Core.Tests.Planning {
    [TestFixture]
    public class PathMapperTests {
        static readonly PathMapping Mapping = new("/downloads", "VIDEO/Downloads");

        [TestCase("/downloads", "VIDEO/Downloads")]
        [TestCase("/downloads/", "VIDEO/Downloads")]
        [TestCase("/downloads/tv", "VIDEO/Downloads/tv")]
        [TestCase("/downloads/tv/", "VIDEO/Downloads/tv")]
        [TestCase("/downloads/tv/Severance", "VIDEO/Downloads/tv/Severance")]
        [TestCase("//downloads//./tv", "VIDEO/Downloads/tv")]
        public void ToLibrarySource_InsideMapping_ReturnsLibraryPath_Test(string downloadDir, string expected) {
            Assert.That(PathMapper.ToLibrarySource(Mapping, downloadDir), Is.EqualTo(expected));
        }

        [TestCase("/downloads2")]
        [TestCase("/downloads2/tv")]
        [TestCase("/Downloads/tv")]
        [TestCase("/data/other")]
        [TestCase("/")]
        [TestCase("downloads")]
        [TestCase("/downloads/../downloads")]
        public void ToLibrarySource_OutsideMapping_ReturnsNull_Test(string downloadDir) {
            Assert.That(PathMapper.ToLibrarySource(Mapping, downloadDir), Is.Null);
        }

        [Test]
        public void ToLibrarySource_TrailingSlashesInMapping_AreIgnored_Test() {
            PathMapping mapping = new("/downloads/", "VIDEO/Downloads/");

            Assert.That(PathMapper.ToLibrarySource(mapping, "/downloads/tv"), Is.EqualTo("VIDEO/Downloads/tv"));
        }

        [TestCase("VIDEO/Downloads", "VIDEO/Downloads", true)]
        [TestCase("VIDEO/Downloads/Sorted", "VIDEO/Downloads", true)]
        [TestCase("VIDEO/Downloads/Sorted", "VIDEO/Downloads/", true)]
        [TestCase("VIDEO/Downloads2", "VIDEO/Downloads", false)]
        [TestCase("VIDEO", "VIDEO/Downloads", false)]
        [TestCase("video/downloads/Sorted", "VIDEO/Downloads", false)]
        public void IsWithin_ByPathPrefix_ReturnsExpected_Test(string path, string root, bool expected) {
            Assert.That(PathMapper.IsWithin(path, root), Is.EqualTo(expected));
        }
    }
}
