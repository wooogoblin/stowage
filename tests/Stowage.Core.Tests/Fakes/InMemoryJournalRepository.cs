using Stowage.Core.Journal;

namespace Stowage.Core.Tests.Fakes {
    public class InMemoryJournalRepository : IJournalRepository {
        public List<JournalEntry> Entries { get; } = [];

        public IReadOnlyList<string> Messages => Entries.Select(e => e.Message).ToList();

        public Task AddAsync(JournalEntry entry, CancellationToken cancellationToken) {
            Entries.Add(entry);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<JournalEntry>> GetAsync(JournalFilter filter, CancellationToken cancellationToken) {
            IEnumerable<JournalEntry> query = Entries;
            if(filter.PlacementId != null) {
                query = query.Where(e => e.PlacementId == filter.PlacementId);
            }

            if(filter.MinLevel != null) {
                query = query.Where(e => e.Level >= filter.MinLevel);
            }

            if(!string.IsNullOrEmpty(filter.Search)) {
                query = query.Where(e => e.Message.Contains(filter.Search, StringComparison.OrdinalIgnoreCase)
                    || e.TorrentName.Contains(filter.Search, StringComparison.OrdinalIgnoreCase));
            }

            return Task.FromResult<IReadOnlyList<JournalEntry>>(
                query.OrderByDescending(e => e.Time).Take(filter.Limit).ToList());
        }

        public Task<int> DeleteBeforeAsync(DateTimeOffset before, CancellationToken cancellationToken) {
            return Task.FromResult(Entries.RemoveAll(e => e.Time < before));
        }
    }
}
