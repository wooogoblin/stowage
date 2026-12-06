using Stowage.Core.Placements;

namespace Stowage.Core.Tests.Fakes {
    public class InMemoryPlacementRepository : IPlacementRepository {
        public List<Placement> Items { get; } = [];
        public int SaveCount { get; private set; }
        public List<(Guid FileId, PlacementFileState State)> SavedFiles { get; } = [];

        public Task<Placement?> FindAsync(Guid id, CancellationToken cancellationToken) {
            return Task.FromResult(Items.FirstOrDefault(p => p.Id == id));
        }

        public Task<Placement?> FindByTorrentAsync(string hash, DateTimeOffset addedAt, CancellationToken cancellationToken) {
            return Task.FromResult(Items.FirstOrDefault(p => p.TorrentHash == hash && p.TorrentAddedAt == addedAt));
        }

        public Task<IReadOnlyList<Placement>> GetAllAsync(CancellationToken cancellationToken) {
            return Task.FromResult<IReadOnlyList<Placement>>(Items.ToList());
        }

        public Task<IReadOnlyList<Placement>> GetByStatusAsync(PlacementStatus status, CancellationToken cancellationToken) {
            return Task.FromResult<IReadOnlyList<Placement>>(Items.Where(placement => placement.Status == status).ToList());
        }

        public Task AddAsync(Placement placement, CancellationToken cancellationToken) {
            Items.Add(placement);
            return Task.CompletedTask;
        }

        public Task SaveAsync(Placement placement, CancellationToken cancellationToken) {
            SaveCount++;
            return Task.CompletedTask;
        }

        public Task SaveFileAsync(PlacementFile file, CancellationToken cancellationToken) {
            SavedFiles.Add((file.Id, file.State));
            return Task.CompletedTask;
        }

        public Task DeleteAsync(Placement placement, CancellationToken cancellationToken) {
            Items.Remove(placement);
            return Task.CompletedTask;
        }

        public Task<int> DeleteFinishedBeforeAsync(
            DateTimeOffset before,
            IReadOnlyCollection<string> activeHashes,
            CancellationToken cancellationToken) {
            int removed = Items.RemoveAll(p =>
                p.Status is PlacementStatus.Done or PlacementStatus.Ignored or PlacementStatus.RolledBack
                && !activeHashes.Contains(p.TorrentHash)
                && p.UpdatedAt < before);
            return Task.FromResult(removed);
        }
    }
}
