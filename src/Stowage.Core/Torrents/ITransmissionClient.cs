using Stowage.Core.Settings;

namespace Stowage.Core.Torrents {
    public interface ITransmissionClient {
        Task<TorrentSnapshot> GetTorrentsAsync(TransmissionConnection connection, CancellationToken cancellationToken);
        Task RemoveWithDataAsync(TransmissionConnection connection, int torrentId, CancellationToken cancellationToken);
        Task<string> GetVersionAsync(TransmissionConnection connection, CancellationToken cancellationToken);
    }
}
