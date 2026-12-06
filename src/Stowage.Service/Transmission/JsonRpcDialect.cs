using System.Text.Json;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;

namespace Stowage.Service.Transmission {
    public class JsonRpcDialect : ITransmissionRpcDialect {
        public TorrentFieldNames Fields { get; } = new(
            "id",
            "hash_string",
            "name",
            "download_dir",
            "status",
            "percent_done",
            "metadata_percent_complete",
            "added_date",
            "done_date",
            "upload_ratio",
            "labels",
            "trackers",
            "files",
            "file_stats",
            "bytes_completed");

        public string BuildSessionRequest() {
            return JsonSerializer.Serialize(new Dictionary<string, object> {
                ["jsonrpc"] = "2.0",
                ["method"] = "session_get",
                ["id"] = 1
            });
        }

        public string BuildGetTorrentsRequest(string? torrentHash) {
            Dictionary<string, object> parameters = new() { ["fields"] = Fields.RequestFields };
            if(torrentHash != null) {
                parameters["ids"] = new[] { torrentHash };
            }

            return JsonSerializer.Serialize(new Dictionary<string, object> {
                ["jsonrpc"] = "2.0",
                ["method"] = "torrent_get",
                ["params"] = parameters,
                ["id"] = 1
            });
        }

        public string BuildRemoveRequest(int torrentId) {
            return JsonSerializer.Serialize(new Dictionary<string, object> {
                ["jsonrpc"] = "2.0",
                ["method"] = "torrent_remove",
                ["params"] = new Dictionary<string, object> {
                    ["ids"] = new[] { torrentId },
                    ["delete_local_data"] = true
                },
                ["id"] = 1
            });
        }

        public JsonElement ReadPayload(JsonElement response) {
            if(response.ValueKind != JsonValueKind.Object) {
                throw new TransmissionException(new LocalizedText(TextCodes.TransmissionInvalidResponse), null);
            }

            if(response.TryGetProperty("error", out JsonElement error)) {
                string message = error.ValueKind == JsonValueKind.Object
                    && error.TryGetProperty("message", out JsonElement text)
                    && text.ValueKind == JsonValueKind.String
                        ? text.GetString()!
                        : error.ToString();
                throw new TransmissionException(new LocalizedText(TextCodes.TransmissionRejected, ("error", message)), null);
            }

            if(!response.TryGetProperty("result", out JsonElement result)) {
                throw new TransmissionException(new LocalizedText(TextCodes.TransmissionInvalidResponse), null);
            }

            return result;
        }
    }
}
