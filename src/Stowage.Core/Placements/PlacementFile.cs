using Stowage.Core.Settings;

namespace Stowage.Core.Placements {
    public class PlacementFile {
        public Guid Id { get; set; }
        public Guid PlacementId { get; set; }
        public int Order { get; set; }
        public string Source { get; set; } = "";
        public string Destination { get; set; } = "";
        public FileAction Action { get; set; }
        public long Length { get; set; }
        public PlacementFileState State { get; set; }
        public FileFingerprint? SourceFingerprint { get; set; }
        public FileFingerprint? ResultFingerprint { get; set; }
    }
}
