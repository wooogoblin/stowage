namespace Stowage.Core.Torrents {
    public enum TorrentStatus {
        Stopped = 0,
        QueuedToVerify = 1,
        Verifying = 2,
        QueuedToDownload = 3,
        Downloading = 4,
        QueuedToSeed = 5,
        Seeding = 6
    }
}
