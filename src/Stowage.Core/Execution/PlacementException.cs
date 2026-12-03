using Stowage.Core.Texts;

namespace Stowage.Core.Execution {
    public class PlacementException(LocalizedText text) : Exception(EnglishTexts.Format(text)) {
        public LocalizedText Text { get; } = text;
    }
}
