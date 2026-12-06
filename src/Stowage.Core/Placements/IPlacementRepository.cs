namespace Stowage.Core.Placements {
    public interface IPlacementRepository {
        Task<Placement?> FindAsync(Guid id, CancellationToken cancellationToken);
        Task<Placement?> FindByTorrentAsync(string hash, DateTimeOffset addedAt, CancellationToken cancellationToken);
        Task<IReadOnlyList<Placement>> GetAllAsync(CancellationToken cancellationToken);
        Task<IReadOnlyList<Placement>> GetByStatusAsync(PlacementStatus status, CancellationToken cancellationToken);
        Task AddAsync(Placement placement, CancellationToken cancellationToken);
        Task SaveAsync(Placement placement, CancellationToken cancellationToken);
        Task SaveFileAsync(PlacementFile file, CancellationToken cancellationToken);
        Task DeleteAsync(Placement placement, CancellationToken cancellationToken);
        Task<int> DeleteFinishedBeforeAsync(
            DateTimeOffset before,
            IReadOnlyCollection<string> activeHashes,
            CancellationToken cancellationToken);
    }
}
