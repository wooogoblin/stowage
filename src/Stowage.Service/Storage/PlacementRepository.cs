using Microsoft.EntityFrameworkCore;
using Stowage.Core.Placements;

namespace Stowage.Service.Storage {
    public class PlacementRepository(StowageDbContext context) : IPlacementRepository {
        IQueryable<Placement> Placements => context.Placements.Include(p => p.Files.OrderBy(f => f.Order));

        public Task<Placement?> FindAsync(Guid id, CancellationToken cancellationToken) {
            return Placements.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        }

        public Task<Placement?> FindByTorrentAsync(string hash, DateTimeOffset addedAt, CancellationToken cancellationToken) {
            return Placements.FirstOrDefaultAsync(
                p => p.TorrentHash == hash && p.TorrentAddedAt == addedAt,
                cancellationToken);
        }

        public async Task<IReadOnlyList<Placement>> GetAllAsync(CancellationToken cancellationToken) {
            return await Placements.ToListAsync(cancellationToken);
        }

        public async Task<IReadOnlyList<Placement>> GetByStatusAsync(PlacementStatus status, CancellationToken cancellationToken) {
            return await Placements.Where(placement => placement.Status == status).ToListAsync(cancellationToken);
        }

        public async Task AddAsync(Placement placement, CancellationToken cancellationToken) {
            context.Placements.Add(placement);
            await SaveChangesAsync(cancellationToken);
        }

        public async Task SaveAsync(Placement placement, CancellationToken cancellationToken) {
            if(context.Entry(placement).State == EntityState.Detached) {
                context.Placements.Update(placement);
            }

            await SaveChangesAsync(cancellationToken);
        }

        public async Task SaveFileAsync(PlacementFile file, CancellationToken cancellationToken) {
            if(context.Entry(file).State == EntityState.Detached) {
                context.PlacementFiles.Update(file);
            }

            await SaveChangesAsync(cancellationToken);
        }

        public async Task DeleteAsync(Placement placement, CancellationToken cancellationToken) {
            context.Placements.Remove(placement);
            await SaveChangesAsync(cancellationToken);
        }

        public Task<int> DeleteFinishedBeforeAsync(
            DateTimeOffset before,
            IReadOnlyCollection<string> activeHashes,
            CancellationToken cancellationToken) {
            string[] hashes = [.. activeHashes];
            return context.Placements
                .Where(p => (p.Status == PlacementStatus.Done
                        || p.Status == PlacementStatus.Ignored
                        || p.Status == PlacementStatus.RolledBack)
                    && p.UpdatedAt < before
                    && !hashes.Contains(p.TorrentHash))
                .ExecuteDeleteAsync(cancellationToken);
        }

        async Task SaveChangesAsync(CancellationToken cancellationToken) {
            try {
                await context.SaveChangesAsync(cancellationToken);
            } catch(DbUpdateException) {
                context.ChangeTracker.Clear();
                throw;
            }
        }
    }
}
