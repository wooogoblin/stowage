namespace Stowage.Service.Transmission {
    public record TorrentFieldNames(
        string Id,
        string HashString,
        string Name,
        string DownloadDir,
        string Status,
        string PercentDone,
        string MetadataPercentComplete,
        string AddedDate,
        string DoneDate,
        string UploadRatio,
        string Labels,
        string Trackers,
        string Files,
        string FileStats,
        string BytesCompleted) {
        public IReadOnlyList<string> RequestFields => [
            Id,
            HashString,
            Name,
            DownloadDir,
            Status,
            PercentDone,
            MetadataPercentComplete,
            AddedDate,
            DoneDate,
            UploadRatio,
            Labels,
            Trackers,
            Files,
            FileStats
        ];
    }
}
