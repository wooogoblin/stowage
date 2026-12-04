using Stowage.Core.Planning;
using Stowage.Core.Texts;

namespace Stowage.Core.Tests.Planning {
    [TestFixture]
    public class LibraryPathValidatorTests {
        [TestCase("VIDEO/Downloads/Severance.S02E03.1080p.WEB-DL.mkv")]
        [TestCase("a")]
        [TestCase("Music/AC-DC/Back in Black (1980)/01. Hells Bells.flac")]
        [TestCase("Café/Saison 1/Épisode 01.mkv")]
        public void Validate_CorrectPath_ReturnsNull_Test(string path) {
            Assert.That(LibraryPathValidator.Validate(path), Is.Null);
        }

        [TestCase("")]
        [TestCase(null)]
        public void Validate_EmptyPath_ReturnsPathNotSet_Test(string? path) {
            Assert.That(LibraryPathValidator.Validate(path), Is.EqualTo(new LocalizedText(TextCodes.PathNotSet)));
        }

        [TestCase("a/../b", "..")]
        [TestCase("../b", "..")]
        [TestCase("a/./b", ".")]
        public void Validate_DotSegment_ReturnsPathDotSegment_Test(string path, string segment) {
            Assert.That(
                LibraryPathValidator.Validate(path),
                Is.EqualTo(new LocalizedText(TextCodes.PathDotSegment, ("path", path), ("segment", segment))));
        }

        [TestCase("a//b")]
        [TestCase("/a/b")]
        [TestCase("a/b/")]
        public void Validate_EmptySegment_ReturnsPathEmptySegment_Test(string path) {
            Assert.That(LibraryPathValidator.Validate(path), Is.EqualTo(new LocalizedText(TextCodes.PathEmptySegment, ("path", path))));
        }

        [TestCase("a/b\tc")]
        [TestCase("a/b\u0000c")]
        public void Validate_ControlCharacters_ReturnsPathInvalidChars_Test(string path) {
            Assert.That(LibraryPathValidator.Validate(path), Is.EqualTo(new LocalizedText(TextCodes.PathInvalidChars, ("path", path))));
        }

        [Platform("Linux")]
        [TestCase("Show: Season 1/ep.mkv")]
        [TestCase("a\\b")]
        [TestCase("name.")]
        [TestCase("name ")]
        public void Validate_LinuxSpecificCharacters_ReturnsNull_Test(string path) {
            Assert.That(LibraryPathValidator.Validate(path), Is.Null);
        }

        [Platform("Win")]
        [TestCase("Show: Season 1/ep.mkv")]
        [TestCase("a/b?c")]
        [TestCase("a\\b")]
        public void Validate_WindowsInvalidCharacters_ReturnsPathInvalidChars_Test(string path) {
            Assert.That(LibraryPathValidator.Validate(path), Is.EqualTo(new LocalizedText(TextCodes.PathInvalidChars, ("path", path))));
        }

        [Platform("Win")]
        [TestCase("a/name.", "name.")]
        [TestCase("a/name ", "name ")]
        public void Validate_WindowsTrailingDotOrSpace_ReturnsPathSegmentTrailingDot_Test(string path, string segment) {
            Assert.That(
                LibraryPathValidator.Validate(path),
                Is.EqualTo(new LocalizedText(TextCodes.PathSegmentTrailingDot, ("segment", segment), ("path", path))));
        }
    }
}
