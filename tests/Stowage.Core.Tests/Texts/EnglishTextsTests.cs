using System.Reflection;
using Stowage.Core.Texts;

namespace Stowage.Core.Tests.Texts {
    [TestFixture]
    public class EnglishTextsTests {
        static readonly IReadOnlyList<string> Codes = typeof(TextCodes)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral)
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToList();

        [Test]
        public void Templates_EveryTextCode_HasEnglishTemplate_Test() {
            Assert.That(Codes.Where(c => !EnglishTexts.Templates.ContainsKey(c)), Is.Empty);
        }

        [Test]
        public void Templates_EveryTemplate_BelongsToTextCode_Test() {
            Assert.That(EnglishTexts.Templates.Keys.Except(Codes), Is.Empty);
        }

        [Test]
        public void Codes_AreUnique_Test() {
            Assert.That(Codes, Is.Unique);
        }

        [Test]
        public void Format_TemplateWithArguments_SubstitutesThem_Test() {
            LocalizedText text = new(
                TextCodes.SharedFile,
                ("path", "VIDEO/Downloads/Severance.S02E03.1080p.WEB-DL.mkv"),
                ("torrent", "Severance.S02.1080p.WEB-DL"));

            Assert.That(
                EnglishTexts.Format(text),
                Is.EqualTo("file VIDEO/Downloads/Severance.S02E03.1080p.WEB-DL.mkv is used by torrent \"Severance.S02.1080p.WEB-DL\""));
        }

        [Test]
        public void Format_ArgumentLookingLikeText_KeepsItAsIs_Test() {
            LocalizedText text = new(TextCodes.TransmissionRejected, ("error", "{\"code\":\"applyDone\",\"args\":{}}"));

            Assert.That(EnglishTexts.Format(text), Is.EqualTo("Transmission rejected the request: {\"code\":\"applyDone\",\"args\":{}}"));
        }

        [Test]
        public void Format_NestedText_FormatsItInPlace_Test() {
            LocalizedText inner = new(TextCodes.DestinationBusy, ("path", "VIDEO/Movies/Dune.Part.Two.2024.2160p.mkv"));
            LocalizedText text = new LocalizedText(TextCodes.ApplyStopped).With("error", inner);

            Assert.That(
                EnglishTexts.Format(text),
                Is.EqualTo("Placing stopped: Path is already taken: VIDEO/Movies/Dune.Part.Two.2024.2160p.mkv"));
        }

        [Test]
        public void Format_TokenArgumentWithBraces_KeepsItAsIs_Test() {
            LocalizedText text = new(TextCodes.TokenNoValue, ("token", "{season}"), ("name", "Sicario.2015.1080p.mkv"));

            Assert.That(EnglishTexts.Format(text), Is.EqualTo("No value for token {season} in \"Sicario.2015.1080p.mkv\""));
        }

        [Test]
        public void Format_PlainText_ReturnsItUnchanged_Test() {
            LocalizedText text = new(TextCodes.Text, ("text", "Placing stopped: Path is already taken: VIDEO/Movies/Dune.mkv"));

            Assert.That(EnglishTexts.Format(text), Is.EqualTo("Placing stopped: Path is already taken: VIDEO/Movies/Dune.mkv"));
        }
    }
}
