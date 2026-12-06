using System.Text.Json;

namespace Stowage.Service.Transmission {
    public interface ITransmissionRpcDialect {
        TorrentFieldNames Fields { get; }
        string BuildSessionRequest();
        string BuildGetTorrentsRequest(string? torrentHash);
        string BuildRemoveRequest(int torrentId);
        JsonElement ReadPayload(JsonElement response);
    }
}
