using System.Text.Json;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;

namespace Stowage.Service.Transmission {
    public class LegacyRpcDialect : ITransmissionRpcDialect {
        const string SuccessResult = "success";

        public TorrentFieldNames Fields { get; } = new(
            "id",
            "hashString",
            "name",
            "downloadDir",
            "status",
            "percentDone",
            "metadataPercentComplete",
            "addedDate",
            "doneDate",
            "uploadRatio",
            "labels",
            "trackers",
            "files",
            "fileStats",
            "bytesCompleted");

        public string BuildSessionRequest() {
            return JsonSerializer.Serialize(new { method = "session-get" });
        }

        public string BuildGetTorrentsRequest(string? torrentHash) {
            Dictionary<string, object> arguments = new() { ["fields"] = Fields.RequestFields };
            if(torrentHash != null) {
                arguments["ids"] = new[] { torrentHash };
            }

            return JsonSerializer.Serialize(new {
                method = "torrent-get",
                arguments
            });
        }

        public string BuildRemoveRequest(int torrentId) {
            return JsonSerializer.Serialize(new Dictionary<string, object> {
                ["method"] = "torrent-remove",
                ["arguments"] = new Dictionary<string, object> {
                    ["ids"] = new[] { torrentId },
                    ["delete-local-data"] = true
                }
            });
        }

        public JsonElement ReadPayload(JsonElement response) {
            if(response.ValueKind != JsonValueKind.Object
                || !response.TryGetProperty("result", out JsonElement result)
                || result.ValueKind != JsonValueKind.String) {
                throw new TransmissionException(new LocalizedText(TextCodes.TransmissionInvalidResponse), null);
            }

            if(result.GetString() != SuccessResult) {
                throw new TransmissionException(
                    new LocalizedText(TextCodes.TransmissionRejected, ("error", result.GetString()!)),
                    null);
            }

            return response.TryGetProperty("arguments", out JsonElement arguments) ? arguments : default;
        }
    }
}
