using Microsoft.EntityFrameworkCore;
using Stowage.Core.Journal;

namespace Stowage.Service.Storage {
    public class JournalRepository(StowageDbContext context) : IJournalRepository {
        public async Task AddAsync(JournalEntry entry, CancellationToken cancellationToken) {
            context.Journal.Add(entry);
            try {
                await context.SaveChangesAsync(cancellationToken);
            } catch(DbUpdateException) {
                context.ChangeTracker.Clear();
                throw;
            }
        }

        public async Task<IReadOnlyList<JournalEntry>> GetAsync(JournalFilter filter, CancellationToken cancellationToken) {
            IQueryable<JournalEntry> query = context.Journal.AsNoTracking();
            if(filter.PlacementId != null) {
                query = query.Where(e => e.PlacementId == filter.PlacementId);
            }

            if(filter.MinLevel != null) {
                JournalLevel[] levels = [.. Enum.GetValues<JournalLevel>().Where(l => l >= filter.MinLevel)];
                query = query.Where(e => levels.Contains(e.Level));
            }

            query = query.OrderByDescending(e => e.Time);
            if(string.IsNullOrWhiteSpace(filter.Search)) {
                return await query.Take(filter.Limit).ToListAsync(cancellationToken);
            }

            List<JournalEntry> entries = [];
            await foreach(JournalEntry entry in query.AsAsyncEnumerable().WithCancellation(cancellationToken)) {
                if(entry.Message.Contains(filter.Search, StringComparison.OrdinalIgnoreCase)
                    || entry.TorrentName.Contains(filter.Search, StringComparison.OrdinalIgnoreCase)) {
                    entries.Add(entry);
                    if(entries.Count == filter.Limit) {
                        break;
                    }
                }
            }

            return entries;
        }

        public Task<int> DeleteBeforeAsync(DateTimeOffset before, CancellationToken cancellationToken) {
            return context.Journal.Where(e => e.Time < before).ExecuteDeleteAsync(cancellationToken);
        }
    }
}
