using Stowage.Core.Texts;

namespace Stowage.Core.Journal {
    public record JournalEntry(
        Guid Id,
        DateTimeOffset Time,
        JournalLevel Level,
        Guid? PlacementId,
        string TorrentName,
        LocalizedText Message);
}
