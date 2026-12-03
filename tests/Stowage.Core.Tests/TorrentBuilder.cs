using Stowage.Core.Torrents;

namespace Stowage.Core.Tests {
    public class TorrentBuilder {
        public const long MiB = 1024L * 1024L;
        public const long GiB = 1024L * MiB;

        string name = "Severance.S02E03.1080p.WEB-DL";
        string hash = "9f3c1d2e4b5a69788796a5b4c3d2e1f001122334";
        int id = 1;
        string downloadDir = "/downloads";
        TorrentStatus status = TorrentStatus.Seeding;
        double percentDone = 1;
        double metadataPercentComplete = 1;
        DateTimeOffset addedAt = new(2026, 11, 20, 18, 30, 0, TimeSpan.Zero);
        DateTimeOffset? doneAt = new(2026, 11, 20, 20, 0, 0, TimeSpan.Zero);
        double uploadRatio = 0.5;
        List<string> labels = [];
        List<string> trackerHosts = [];
        List<TorrentFileDto> files = [];

        public static TorrentBuilder Create(string name) {
            return new TorrentBuilder { name = name };
        }

        public TorrentBuilder WithHash(string hash) {
            this.hash = hash;
            return this;
        }

        public TorrentBuilder WithId(int id) {
            this.id = id;
            return this;
        }

        public TorrentBuilder In(string downloadDir) {
            this.downloadDir = downloadDir;
            return this;
        }

        public TorrentBuilder WithStatus(TorrentStatus status) {
            this.status = status;
            return this;
        }

        public TorrentBuilder WithPercentDone(double percentDone) {
            this.percentDone = percentDone;
            return this;
        }

        public TorrentBuilder WithMetadata(double metadataPercentComplete) {
            this.metadataPercentComplete = metadataPercentComplete;
            return this;
        }

        public TorrentBuilder AddedAt(DateTimeOffset addedAt) {
            this.addedAt = addedAt;
            return this;
        }

        public TorrentBuilder DoneAt(DateTimeOffset? doneAt) {
            this.doneAt = doneAt;
            return this;
        }

        public TorrentBuilder WithRatio(double uploadRatio) {
            this.uploadRatio = uploadRatio;
            return this;
        }

        public TorrentBuilder WithLabels(params string[] labels) {
            this.labels = [.. labels];
            return this;
        }

        public TorrentBuilder WithTrackers(params string[] trackerHosts) {
            this.trackerHosts = [.. trackerHosts];
            return this;
        }

        public TorrentBuilder WithFile(string path, long length, bool wanted = true, long? bytesCompleted = null) {
            files.Add(new TorrentFileDto(path, length, bytesCompleted ?? length, wanted));
            return this;
        }

        public TorrentDto Build() {
            return new TorrentDto(
                id,
                hash,
                name,
                downloadDir,
                status,
                percentDone,
                metadataPercentComplete,
                addedAt,
                doneAt,
                uploadRatio,
                labels,
                trackerHosts,
                files);
        }
    }
}
