using Stowage.Core.Cleanup;
using Stowage.Core.Facades.Models;
using Stowage.Core.Journal;
using Stowage.Core.Placements;
using Stowage.Core.Processing;
using Stowage.Core.Settings;
using Stowage.Core.Texts;
using Stowage.Core.Validation;

namespace Stowage.Core.Facades {
    public class PlacementFacade(
        IPlacementRepository placementRepository,
        ISettingsRepository settingsRepository,
        IJournalRepository journalRepository,
        PlacementCommandQueue commandQueue) {
        const int JournalLimit = 200;

        public async Task<IReadOnlyList<PlacementSummaryDto>> GetListAsync(CancellationToken cancellationToken) {
            StowageSettings settings = await settingsRepository.GetAsync(cancellationToken);
            IReadOnlyList<Placement> placements = await placementRepository.GetAllAsync(cancellationToken);
            return placements
                .OrderByDescending(p => p.UpdatedAt)
                .Select(p => ToSummary(p, settings))
                .ToList();
        }

        public async Task<PlacementDetailDto?> GetDetailAsync(Guid id, CancellationToken cancellationToken) {
            Placement? placement = await placementRepository.FindAsync(id, cancellationToken);
            if(placement == null) {
                return null;
            }

            StowageSettings settings = await settingsRepository.GetAsync(cancellationToken);
            IReadOnlyList<JournalEntry> journal = await journalRepository.GetAsync(
                new JournalFilter(id, null, null, JournalLimit),
                cancellationToken);
            return new PlacementDetailDto(ToSummary(placement, settings)) {
                Action = placement.Action,
                CoversAllFiles = placement.CoversAllFiles,
                CleanupBlocked = IsCleanupBlocked(placement, settings),
                Files = placement.Files
                    .OrderBy(f => f.Order)
                    .Select(f => new PlacementFileDto(f.Source, f.Destination, f.Action, f.Length, f.State))
                    .ToList(),
                SkippedFiles = placement.SkippedFiles,
                Journal = journal
            };
        }

        public async Task<bool> EnqueueCommandAsync(
            Guid id,
            PlacementCommandKind kind,
            Guid? categoryId,
            CancellationToken cancellationToken) {
            Placement? placement = await placementRepository.FindAsync(id, cancellationToken);
            if(placement == null) {
                return false;
            }

            StowageSettings settings = await settingsRepository.GetAsync(cancellationToken);
            if(!PlacementActions.GetAvailable(placement, settings.Mode).Contains(kind)) {
                throw new StowageValidationException([
                    new ValidationError(
                        "kind",
                        new LocalizedText(TextCodes.ActionUnavailable)
                            .With("action", PlacementTexts.Command(kind))
                            .With("status", PlacementTexts.Status(placement.Status)))
                ]);
            }

            if(kind == PlacementCommandKind.AssignCategory && settings.Categories.All(c => c.Id != categoryId)) {
                throw new StowageValidationException([new ValidationError("categoryId", new LocalizedText(TextCodes.CategoryNotFound))]);
            }

            commandQueue.Enqueue(new PlacementCommand(id, kind, categoryId));
            return true;
        }

        public async Task<int> EnqueueApproveAllAsync(CancellationToken cancellationToken) {
            StowageSettings settings = await settingsRepository.GetAsync(cancellationToken);
            IReadOnlyList<Placement> placements = await placementRepository.GetAllAsync(cancellationToken);
            int count = 0;
            foreach(Placement placement in placements) {
                if(PlacementActions.GetAvailable(placement, settings.Mode).Contains(PlacementCommandKind.Approve)) {
                    commandQueue.Enqueue(new PlacementCommand(placement.Id, PlacementCommandKind.Approve, null));
                    count++;
                }
            }

            return count;
        }

        static bool IsCleanupBlocked(Placement placement, StowageSettings settings) {
            return placement.Status == PlacementStatus.Done
                && !placement.SourceRemoved
                && CleanupDecider.HasUnplacedFiles(placement)
                && (placement.Action == FileAction.Move
                    || CleanupDecider.PolicyFor(placement, settings).Kind != CleanupKind.Never);
        }

        PlacementSummaryDto ToSummary(Placement placement, StowageSettings settings) {
            return new PlacementSummaryDto(
                placement.Id,
                placement.TorrentName,
                placement.Status,
                placement.CategoryId,
                settings.Categories.FirstOrDefault(c => c.Id == placement.CategoryId)?.Name,
                placement.Reason,
                placement.Error,
                placement.DestinationRoot,
                placement.Files.Count,
                placement.Files.Sum(f => f.Length),
                placement.SkippedFiles.Count,
                placement.SourceRemoved,
                commandQueue.FindQueued(placement.Id),
                PlacementActions.GetAvailable(placement, settings.Mode).OrderBy(k => k).ToList(),
                placement.UpdatedAt);
        }
    }
}
