using Stowage.Core.Placements;
using Stowage.Core.Texts;

namespace Stowage.Core.Journal {
    public static class JournalRepositoryExtensions {
        public static Task WriteAsync(
            this IJournalRepository repository,
            TimeProvider timeProvider,
            Placement placement,
            JournalLevel level,
            LocalizedText message,
            CancellationToken cancellationToken) {
            return repository.AddAsync(
                new JournalEntry(Guid.NewGuid(), timeProvider.GetUtcNow(), level, placement.Id, placement.TorrentName, message),
                cancellationToken);
        }
    }
}
