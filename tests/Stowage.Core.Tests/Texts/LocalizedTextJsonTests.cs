using Stowage.Core.Texts;

namespace Stowage.Core.Tests.Texts {
    [TestFixture]
    public class LocalizedTextJsonTests {
        [Test]
        public void Serialize_Text_WritesCodeAndArgs_Test() {
            LocalizedText text = new(TextCodes.ApplyDone, ("installed", "3"), ("skipped", "1"));

            Assert.That(
                LocalizedTextJson.Serialize(text),
                Is.EqualTo("{\"code\":\"applyDone\",\"args\":{\"installed\":\"3\",\"skipped\":\"1\"}}"));
        }

        [Test]
        public void Parse_SerializedText_ReturnsSameText_Test() {
            LocalizedText text = new(TextCodes.CategoryAssigned, ("category", "Movies"));

            Assert.That(LocalizedTextJson.Parse(LocalizedTextJson.Serialize(text)), Is.EqualTo(text));
        }

        [Test]
        public void Serialize_NestedText_WritesItAsObject_Test() {
            LocalizedText text = new LocalizedText(TextCodes.ApplyStopped).With("error", new LocalizedText(TextCodes.DestinationBusy, ("path", "a.mkv")));

            Assert.That(
                LocalizedTextJson.Serialize(text),
                Is.EqualTo("{\"code\":\"applyStopped\",\"args\":{},\"nested\":{\"error\":{\"code\":\"destinationBusy\",\"args\":{\"path\":\"a.mkv\"}}}}"));
        }

        [Test]
        public void Parse_SerializedNestedText_ReturnsSameText_Test() {
            LocalizedText text = new LocalizedText(TextCodes.ActionUnavailable)
                .With("action", new LocalizedText(TextCodes.CommandRollback))
                .With("status", new LocalizedText(TextCodes.StatusDone));

            Assert.That(LocalizedTextJson.Parse(LocalizedTextJson.Serialize(text)), Is.EqualTo(text));
        }

        [TestCase("Найдена раздача")]
        [TestCase("Раскладка остановлена: Путь уже занят: VIDEO/Movies/Dune.mkv")]
        [TestCase("{season} нет значения")]
        [TestCase("{\"code\":\"applyDone\"}")]
        [TestCase("{\"text\":\"Найдена раздача\"}")]
        [TestCase("")]
        public void Parse_StringFromVersion010_ReturnsPlainText_Test(string stored) {
            Assert.That(LocalizedTextJson.Parse(stored), Is.EqualTo(new LocalizedText(TextCodes.Text, ("text", stored))));
        }

        [Test]
        public void TryParse_PlainString_ReturnsNull_Test() {
            Assert.That(LocalizedTextJson.TryParse("Severance.S02E03.1080p.WEB-DL.mkv"), Is.Null);
        }
    }
}
