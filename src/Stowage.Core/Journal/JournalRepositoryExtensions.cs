using Stowage.Core.Placements;

namespace Stowage.Core.Journal {
    public static class JournalRepositoryExtensions {
        public static Task WriteAsync(
            this IJournalRepository repository,
            TimeProvider timeProvider,
            Placement placement,
            JournalLevel level,
            string message,
            CancellationToken cancellationToken) {
            return repository.AddAsync(
                new JournalEntry(Guid.NewGuid(), timeProvider.GetUtcNow(), level, placement.Id, placement.TorrentName, message),
                cancellationToken);
        }
    }
}
