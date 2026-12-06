using Stowage.Core.Execution;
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
        PlacementCommandQueue commandQueue,
        PlacementExecutor executor) {
        const int JournalLimit = 200;

        public async Task<IReadOnlyList<PlacementSummaryDto>> GetListAsync(CancellationToken cancellationToken) {
            StowageSettings settings = await settingsRepository.GetAsync(cancellationToken);
            IReadOnlyList<Placement> placements = await placementRepository.GetAllAsync(cancellationToken);
            return placements
                .OrderByDescending(p => p.UpdatedAt)
                .Select(p => ToSummary(p, settings, includeRollback: !p.SourceRemoved))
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
            PlacementSummaryDto summary = ToSummary(placement, settings);
            bool canRollback = summary.AvailableActions.Contains(PlacementCommandKind.Rollback);
            LocalizedText? rollbackError = null;
            List<PlacementFileDto> files = [];
            foreach(PlacementFile file in placement.Files.OrderBy(f => f.Order)) {
                cancellationToken.ThrowIfCancellationRequested();
                (bool sourceMissing, bool destinationMissing, LocalizedText? error) =
                    executor.InspectFile(file, canRollback && rollbackError == null);
                rollbackError ??= error;
                files.Add(new PlacementFileDto(file.Source, file.Destination, file.Action, file.Length, file.State) {
                    SourceMissing = sourceMissing,
                    DestinationMissing = destinationMissing
                });
            }

            if(rollbackError != null) {
                summary = summary with {
                    AvailableActions = summary.AvailableActions.Where(kind => kind != PlacementCommandKind.Rollback).ToList()
                };
            }

            return new PlacementDetailDto(summary) {
                Action = placement.Action,
                CoversAllFiles = placement.CoversAllFiles,
                Files = files,
                SkippedFiles = placement.SkippedFiles,
                Journal = journal,
                TorrentPresent = placement.TorrentPresent,
                PlannedCleanup = placement.PlannedCleanup,
                RollbackError = rollbackError
            };
        }

        public async Task<bool> EnqueueCommandAsync(
            Guid id,
            PlacementCommandKind kind,
            Guid? categoryId,
            CancellationToken cancellationToken,
            Guid? planVersion = null) {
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

            if(kind == PlacementCommandKind.Rollback && GetRollbackError(placement) is { } rollbackError) {
                throw new StowageValidationException([new ValidationError("kind", rollbackError)]);
            }

            if(kind == PlacementCommandKind.Approve && (planVersion == null || planVersion != placement.GetPlanVersion())) {
                throw new StowageValidationException([
                    new ValidationError("planVersion", new LocalizedText(TextCodes.PlanChangedApproveAgain))
                ]);
            }

            commandQueue.Enqueue(new PlacementCommand(id, kind, categoryId, planVersion));
            return true;
        }

        public async Task<int> EnqueueApproveAllAsync(
            IReadOnlyDictionary<Guid, Guid> planVersions,
            CancellationToken cancellationToken) {
            StowageSettings settings = await settingsRepository.GetAsync(cancellationToken);
            IReadOnlyList<Placement> placements = await placementRepository.GetAllAsync(cancellationToken);
            int count = 0;
            foreach(Placement placement in placements) {
                if(!PlacementActions.GetAvailable(placement, settings.Mode).Contains(PlacementCommandKind.Approve)) {
                    continue;
                }

                Guid? version = placement.GetPlanVersion();
                if(!planVersions.TryGetValue(placement.Id, out Guid reviewed) || reviewed != version) {
                    continue;
                }

                commandQueue.Enqueue(new PlacementCommand(placement.Id, PlacementCommandKind.Approve, null, reviewed));
                count++;
            }

            return count;
        }

        PlacementSummaryDto ToSummary(Placement placement, StowageSettings settings, bool includeRollback = true) {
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
                PlacementActions.GetAvailable(placement, settings.Mode)
                    .Where(kind => includeRollback || kind != PlacementCommandKind.Rollback)
                    .OrderBy(k => k)
                    .ToList(),
                placement.UpdatedAt) {
                PlanVersion = placement.Status == PlacementStatus.Planned ? placement.GetPlanVersion() : null
            };
        }

        LocalizedText? GetRollbackError(Placement placement) {
            try {
                executor.ValidateRollback(placement);
                return null;
            } catch(PlacementException ex) {
                return ex.Text;
            }
        }

    }
}
