using Stowage.Core.Placements;
using Stowage.Core.Planning;
using Stowage.Core.Settings;
using Stowage.Core.Texts;

namespace Stowage.Service.Tests.Support {
    public static class PlacementFactory {
        public static readonly DateTimeOffset BaseTime = new(2026, 11, 20, 18, 30, 0, TimeSpan.Zero);
        public static readonly DateTime FileTime = new(2026, 11, 20, 20, 0, 0, 123, DateTimeKind.Utc);

        public static Placement Create(string name, string hash, int fileCount = 2, PlacementStatus status = PlacementStatus.Planned) {
            Guid id = Guid.NewGuid();
            Placement placement = new() {
                Id = id,
                TorrentHash = hash,
                TorrentAddedAt = BaseTime,
                TorrentId = 7,
                TorrentName = name,
                Status = status,
                CategoryId = Guid.Parse("2cb9e854-07db-4a67-9a51-590cc4cbef8b"),
                Reason = new LocalizedText(TextCodes.RuleMatched, ("rule", "TV episode by season number")),
                Action = FileAction.Hardlink,
                DestinationRoot = "VIDEO/Series",
                CoversAllFiles = true,
                SkippedFiles = [new SkippedFile($"{name}/RARBG.txt", SkipReason.Extra, null)],
                CreatedAt = BaseTime,
                UpdatedAt = BaseTime,
                Files = []
            };
            for(int index = 0; index < fileCount; index++) {
                placement.Files.Add(new PlacementFile {
                    Id = Guid.NewGuid(),
                    PlacementId = id,
                    Order = index,
                    Source = $"VIDEO/Downloads/{name}/{name}.E{index + 1:00}.mkv",
                    Destination = $"VIDEO/Series/Severance/Season 02/{name}.E{index + 1:00}.mkv",
                    Action = FileAction.Hardlink,
                    Length = 1_500_000_000 + index,
                    State = PlacementFileState.Pending
                });
            }

            return placement;
        }
    }
}
