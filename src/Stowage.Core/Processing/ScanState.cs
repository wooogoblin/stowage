using Stowage.Core.Texts;

namespace Stowage.Core.Processing {
    public class ScanState {
        record Snapshot(
            bool TransmissionConnected,
            LocalizedText? TransmissionError,
            string? TransmissionVersion,
            DateTimeOffset? LastScanAt,
            DateTimeOffset? NextScanAt);

        readonly object syncRoot = new();
        volatile Snapshot snapshot = new(false, null, null, null, null);

        public bool TransmissionConnected {
            get => snapshot.TransmissionConnected;
            set => Update(s => s with { TransmissionConnected = value });
        }

        public LocalizedText? TransmissionError {
            get => snapshot.TransmissionError;
            set => Update(s => s with { TransmissionError = value });
        }

        public string? TransmissionVersion {
            get => snapshot.TransmissionVersion;
            set => Update(s => s with { TransmissionVersion = value });
        }

        public DateTimeOffset? LastScanAt {
            get => snapshot.LastScanAt;
            set => Update(s => s with { LastScanAt = value });
        }

        public DateTimeOffset? NextScanAt {
            get => snapshot.NextScanAt;
            set => Update(s => s with { NextScanAt = value });
        }

        void Update(Func<Snapshot, Snapshot> change) {
            lock(syncRoot) {
                snapshot = change(snapshot);
            }
        }
    }
}
