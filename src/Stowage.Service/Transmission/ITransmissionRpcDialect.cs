using System.Text.Json;

namespace Stowage.Service.Transmission {
    public interface ITransmissionRpcDialect {
        TorrentFieldNames Fields { get; }
        string BuildSessionRequest();
        string BuildGetTorrentsRequest();
        string BuildRemoveRequest(string torrentHash);
        JsonElement ReadPayload(JsonElement response);
    }
}
