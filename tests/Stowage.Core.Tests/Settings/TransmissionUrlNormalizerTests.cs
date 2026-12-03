using Stowage.Core.Settings;

namespace Stowage.Core.Tests.Settings {
    [TestFixture]
    public class TransmissionUrlNormalizerTests {
        [TestCase("192.168.1.47:9091", "http://192.168.1.47:9091/transmission/rpc")]
        [TestCase("http://nas:9091/", "http://nas:9091/transmission/rpc")]
        [TestCase("http://nas:9091", "http://nas:9091/transmission/rpc")]
        [TestCase("https://nas.example/tr/rpc", "https://nas.example/tr/rpc")]
        [TestCase("https://nas.example/tr/rpc/", "https://nas.example/tr/rpc/")]
        [TestCase("  http://transmission:9091/transmission/rpc  ", "http://transmission:9091/transmission/rpc")]
        [TestCase("transmission:9091/transmission/rpc", "http://transmission:9091/transmission/rpc")]
        [TestCase("nas.local", "http://nas.local/transmission/rpc")]
        [TestCase("http://nas:9091?debug=1", "http://nas:9091/transmission/rpc?debug=1")]
        [TestCase("http://nas:9091/#top", "http://nas:9091/transmission/rpc#top")]
        [TestCase("ftp://nas.local", "ftp://nas.local/transmission/rpc")]
        [TestCase("", "")]
        [TestCase("   ", "")]
        public void Normalize_Url_ReturnsNormalizedUrl_Test(string url, string expected) {
            Assert.That(TransmissionUrlNormalizer.Normalize(url), Is.EqualTo(expected));
        }
    }
}
