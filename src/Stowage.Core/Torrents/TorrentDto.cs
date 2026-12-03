namespace Stowage.Core.Torrents {
    public record TorrentDto(
        int Id,
        string Hash,
        string Name,
        string DownloadDir,
        TorrentStatus Status,
        double PercentDone,
        double MetadataPercentComplete,
        DateTimeOffset AddedAt,
        DateTimeOffset? DoneAt,
        double UploadRatio,
        IReadOnlyList<string> Labels,
        IReadOnlyList<string> TrackerHosts,
        IReadOnlyList<TorrentFileDto> Files) {
        public bool IsComplete =>
            Status is not (TorrentStatus.QueuedToVerify or TorrentStatus.Verifying
                or TorrentStatus.QueuedToDownload or TorrentStatus.Downloading)
            && PercentDone >= 1
            && MetadataPercentComplete >= 1
            && Files.Any(f => f.Wanted)
            && Files.All(f => !f.Wanted || f.BytesCompleted == f.Length);
    }
}
