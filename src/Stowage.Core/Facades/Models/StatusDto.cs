using Stowage.Core.Placements;
using Stowage.Core.Settings;

namespace Stowage.Core.Facades.Models {
    public record StatusDto(
        ProcessingMode Mode,
        TransmissionStatusDto Transmission,
        DateTimeOffset? LastScanAt,
        DateTimeOffset? NextScanAt,
        IReadOnlyDictionary<PlacementStatus, int> Counts);
}
