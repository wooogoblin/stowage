using Stowage.Core.Texts;

namespace Stowage.Core.Tests.Texts {
    [TestFixture]
    public class LocalizedTextTests {
        [Test]
        public void Equals_SameCodeAndArgsInOtherOrder_IsTrue_Test() {
            LocalizedText first = new(TextCodes.ApplyDone, ("installed", "2"), ("skipped", "0"));
            LocalizedText second = new(TextCodes.ApplyDone, ("skipped", "0"), ("installed", "2"));

            Assert.That(first, Is.EqualTo(second));
            Assert.That(first.GetHashCode(), Is.EqualTo(second.GetHashCode()));
        }

        [TestCase(TextCodes.ApplyDone, "2", "1")]
        [TestCase(TextCodes.ApplyDone, "3", "0")]
        [TestCase(TextCodes.MoveNeedsAllFiles, "2", "0")]
        public void Equals_DifferentCodeOrArgs_IsFalse_Test(string code, string installed, string skipped) {
            LocalizedText text = new(TextCodes.ApplyDone, ("installed", "2"), ("skipped", "0"));

            Assert.That(text, Is.Not.EqualTo(new LocalizedText(code, ("installed", installed), ("skipped", skipped))));
        }

        [Test]
        public void Equals_MissingArg_IsFalse_Test() {
            LocalizedText text = new(TextCodes.ApplyDone, ("installed", "2"), ("skipped", "0"));

            Assert.That(text, Is.Not.EqualTo(new LocalizedText(TextCodes.ApplyDone, ("installed", "2"))));
        }

        [Test]
        public void Equals_SameNestedText_IsTrue_Test() {
            LocalizedText first = new LocalizedText(TextCodes.ApplyStopped).With("error", new LocalizedText(TextCodes.DestinationBusy, ("path", "a.mkv")));
            LocalizedText second = new LocalizedText(TextCodes.ApplyStopped).With("error", new LocalizedText(TextCodes.DestinationBusy, ("path", "a.mkv")));

            Assert.That(first, Is.EqualTo(second));
        }

        [TestCase(TextCodes.DestinationBusy, "b.mkv")]
        [TestCase(TextCodes.SourceFileChanged, "a.mkv")]
        public void Equals_DifferentNestedText_IsFalse_Test(string code, string path) {
            LocalizedText text = new LocalizedText(TextCodes.ApplyStopped).With("error", new LocalizedText(TextCodes.DestinationBusy, ("path", "a.mkv")));

            Assert.That(text, Is.Not.EqualTo(new LocalizedText(TextCodes.ApplyStopped).With("error", new LocalizedText(code, ("path", path)))));
        }

        [Test]
        public void Equals_MissingNestedText_IsFalse_Test() {
            LocalizedText text = new LocalizedText(TextCodes.ApplyStopped).With("error", new LocalizedText(TextCodes.DestinationBusy, ("path", "a.mkv")));

            Assert.That(text, Is.Not.EqualTo(new LocalizedText(TextCodes.ApplyStopped)));
        }

        [Test]
        public void With_ExistingText_KeepsItUnchanged_Test() {
            LocalizedText text = new(TextCodes.ApplyStopped);

            text.With("error", new LocalizedText(TextCodes.DestinationBusy, ("path", "a.mkv")));

            Assert.That(text.Nested, Is.Empty);
        }
    }
}
