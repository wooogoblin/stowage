using Stowage.Core.Placements;
using Stowage.Core.Settings;

namespace Stowage.Core.Facades.Models {
    public record PlacementFileDto(
        string Source,
        string Destination,
        FileAction Action,
        long Length,
        PlacementFileState State) {
        public bool SourceMissing { get; init; }
        public bool DestinationMissing { get; init; }
    }
}
