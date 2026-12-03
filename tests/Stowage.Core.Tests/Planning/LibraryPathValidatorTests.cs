using Stowage.Core.Planning;

namespace Stowage.Core.Tests.Planning {
    [TestFixture]
    public class LibraryPathValidatorTests {
        [TestCase("VIDEO/Downloads/Severance.S02E03.1080p.WEB-DL.mkv")]
        [TestCase("a")]
        [TestCase("Music/AC-DC/Back in Black (1980)/01. Hells Bells.flac")]
        [TestCase("Шоу/Сезон 1/Серия 01.mkv")]
        public void Validate_CorrectPath_ReturnsNull_Test(string path) {
            Assert.That(LibraryPathValidator.Validate(path), Is.Null);
        }

        [TestCase("", "Путь не указан.")]
        [TestCase(null, "Путь не указан.")]
        [TestCase("a/../b", "Путь «a/../b» содержит элемент «..».")]
        [TestCase("../b", "Путь «../b» содержит элемент «..».")]
        [TestCase("a/./b", "Путь «a/./b» содержит элемент «.».")]
        [TestCase("a//b", "Путь «a//b» содержит пустой элемент.")]
        [TestCase("/a/b", "Путь «/a/b» содержит пустой элемент.")]
        [TestCase("a/b/", "Путь «a/b/» содержит пустой элемент.")]
        [TestCase("a/b\tc", "Путь «a/b\tc» содержит недопустимые символы.")]
        [TestCase("a/b\u0000c", "Путь «a/b\u0000c» содержит недопустимые символы.")]
        public void Validate_IncorrectPath_ReturnsError_Test(string? path, string expected) {
            Assert.That(LibraryPathValidator.Validate(path), Is.EqualTo(expected));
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
        [TestCase("Show: Season 1/ep.mkv", "Путь «Show: Season 1/ep.mkv» содержит недопустимые символы.")]
        [TestCase("a/b?c", "Путь «a/b?c» содержит недопустимые символы.")]
        [TestCase("a\\b", "Путь «a\\b» содержит недопустимые символы.")]
        [TestCase("a/name.", "Элемент «name.» пути «a/name.» оканчивается точкой или пробелом.")]
        [TestCase("a/name ", "Элемент «name » пути «a/name » оканчивается точкой или пробелом.")]
        public void Validate_WindowsSpecificCharacters_ReturnsError_Test(string path, string expected) {
            Assert.That(LibraryPathValidator.Validate(path), Is.EqualTo(expected));
        }
    }
}
