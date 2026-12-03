using Stowage.Core.Texts;

namespace Stowage.Core.Torrents {
    public class TransmissionException(LocalizedText text, Exception? inner) : Exception(EnglishTexts.Format(text), inner) {
        public LocalizedText Text { get; } = text;
    }
}
