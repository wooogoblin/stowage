using Stowage.Core.Texts;

namespace Stowage.Core.Journal {
    public static class JournalSearch {
        public static bool Matches(JournalEntry entry, string search, IReadOnlyCollection<string> codes) {
            return entry.TorrentName.Contains(search, StringComparison.OrdinalIgnoreCase)
                || EnglishTexts.Format(entry.Message).Contains(search, StringComparison.OrdinalIgnoreCase)
                || HasCode(entry.Message, codes);
        }

        static bool HasCode(LocalizedText text, IReadOnlyCollection<string> codes) {
            return codes.Contains(text.Code) || text.Nested.Values.Any(n => HasCode(n, codes));
        }
    }
}
