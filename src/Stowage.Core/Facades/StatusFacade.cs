using Stowage.Core.Facades.Models;
using Stowage.Core.Placements;
using Stowage.Core.Processing;
using Stowage.Core.Settings;

namespace Stowage.Core.Facades {
    public class StatusFacade(
        ISettingsRepository settingsRepository,
        IPlacementRepository placementRepository,
        ScanState scanState) {
        public async Task<StatusDto> GetAsync(CancellationToken cancellationToken) {
            StowageSettings settings = await settingsRepository.GetAsync(cancellationToken);
            IReadOnlyList<Placement> placements = await placementRepository.GetAllAsync(cancellationToken);
            Dictionary<PlacementStatus, int> counts = Enum.GetValues<PlacementStatus>()
                .ToDictionary(status => status, status => placements.Count(p => p.Status == status));
            return new StatusDto(
                settings.Mode,
                new TransmissionStatusDto(
                    scanState.TransmissionConnected,
                    scanState.TransmissionError,
                    scanState.TransmissionVersion),
                scanState.LastScanAt,
                scanState.NextScanAt,
                counts);
        }
    }
}
