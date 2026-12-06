using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Stowage.Core.Settings;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;

namespace Stowage.Service.Transmission {
    public class TransmissionRpcClient(
        HttpClient httpClient,
        TransmissionSessionState state,
        ILogger<TransmissionRpcClient> logger) : ITransmissionClient {
        const string SessionIdHeader = "X-Transmission-Session-Id";
        const int MaxSessionRetries = 3;

        static readonly JsonRpcDialect JsonRpc = new();
        static readonly LegacyRpcDialect Legacy = new();

        public Task<TorrentSnapshot> GetTorrentsAsync(TransmissionConnection connection, CancellationToken cancellationToken) {
            return GetTorrentsAsync(connection, null, cancellationToken);
        }

        public Task<TorrentSnapshot> GetTorrentAsync(
            TransmissionConnection connection, string torrentHash, CancellationToken cancellationToken) {
            return GetTorrentsAsync(connection, torrentHash, cancellationToken);
        }

        Task<TorrentSnapshot> GetTorrentsAsync(
            TransmissionConnection connection, string? torrentHash, CancellationToken cancellationToken) {
            return ExecuteAsync(
                connection,
                async dialect => {
                    (HttpResponseMessage message, string? sessionId) =
                        await SendRawAsync(connection, dialect.BuildGetTorrentsRequest(torrentHash), cancellationToken);
                    using HttpResponseMessage response = message;
                    JsonElement payload = dialect.ReadPayload(await ReadResponseAsync(response, cancellationToken));
                    if(payload.ValueKind != JsonValueKind.Object
                        || !payload.TryGetProperty("torrents", out JsonElement torrents)
                        || torrents.ValueKind != JsonValueKind.Array) {
                        throw new TransmissionException(new LocalizedText(TextCodes.TransmissionInvalidResponse), null);
                    }

                    return ReadTorrents(torrents, dialect.Fields) with { SessionId = sessionId };
                },
                cancellationToken);
        }

        public Task RemoveWithDataAsync(
            TransmissionConnection connection,
            int torrentId,
            TorrentSnapshot verifiedSnapshot,
            CancellationToken cancellationToken) {
            if(string.IsNullOrEmpty(verifiedSnapshot.SessionId)) {
                throw new TransmissionException(new LocalizedText(TextCodes.TransmissionSessionRejected), null);
            }

            return ExecuteAsync(
                connection,
                async dialect => {
                    dialect.ReadPayload(await SendAsync(
                        connection, dialect.BuildRemoveRequest(torrentId), cancellationToken, verifiedSnapshot));
                    return true;
                },
                cancellationToken);
        }

        public Task<string> GetVersionAsync(TransmissionConnection connection, CancellationToken cancellationToken) {
            return ExecuteAsync(
                connection,
                async dialect => {
                    JsonElement payload = dialect.ReadPayload(
                        await SendAsync(connection, dialect.BuildSessionRequest(), cancellationToken));
                    if(payload.ValueKind != JsonValueKind.Object
                        || !payload.TryGetProperty("version", out JsonElement version)
                        || version.ValueKind != JsonValueKind.String) {
                        throw new TransmissionException(new LocalizedText(TextCodes.TransmissionInvalidResponse), null);
                    }

                    return version.GetString()!;
                },
                cancellationToken);
        }

        async Task<T> ExecuteAsync<T>(
            TransmissionConnection connection,
            Func<ITransmissionRpcDialect, Task<T>> operation,
            CancellationToken cancellationToken) {
            if(connection.Url.Length == 0) {
                throw new TransmissionException(new LocalizedText(TextCodes.TransmissionUrlNotSet), null);
            }

            state.SwitchTo(connection);
            try {
                ITransmissionRpcDialect dialect = state.Dialect ?? await DetectDialectAsync(connection, cancellationToken);
                state.Dialect = dialect;
                return await operation(dialect);
            } catch(TransmissionException) {
                state.ResetDialect();
                throw;
            }
        }

        async Task<ITransmissionRpcDialect> DetectDialectAsync(
            TransmissionConnection connection,
            CancellationToken cancellationToken) {
            (HttpResponseMessage message, _) = await SendRawAsync(connection, JsonRpc.BuildSessionRequest(), cancellationToken);
            using HttpResponseMessage response = message;
            if(response.StatusCode == HttpStatusCode.BadRequest) {
                return Legacy;
            }

            JsonElement document = await ReadResponseAsync(response, cancellationToken);
            bool isJsonRpc = document.ValueKind == JsonValueKind.Object && document.TryGetProperty("jsonrpc", out _);
            return isJsonRpc ? JsonRpc : Legacy;
        }

        async Task<JsonElement> SendAsync(
            TransmissionConnection connection,
            string body,
            CancellationToken cancellationToken,
            TorrentSnapshot? verifiedSnapshot = null) {
            (HttpResponseMessage message, _) = await SendRawAsync(connection, body, cancellationToken, verifiedSnapshot);
            using HttpResponseMessage response = message;
            return await ReadResponseAsync(response, cancellationToken);
        }

        async Task<(HttpResponseMessage Response, string? SessionId)> SendRawAsync(
            TransmissionConnection connection,
            string body,
            CancellationToken cancellationToken,
            TorrentSnapshot? verifiedSnapshot = null) {
            for(int attempt = 0; ; attempt++) {
                string? requestSessionId = verifiedSnapshot == null ? state.SessionId : verifiedSnapshot.SessionId;
                using HttpRequestMessage request = CreateRequest(connection, body, requestSessionId);
                HttpResponseMessage response;
                try {
                    response = await httpClient.SendAsync(request, cancellationToken);
                } catch(HttpRequestException ex) {
                    throw new TransmissionException(new LocalizedText(TextCodes.TransmissionUnavailable, ("error", ex.Message)), ex);
                } catch(TaskCanceledException ex) when(!cancellationToken.IsCancellationRequested) {
                    throw new TransmissionException(new LocalizedText(TextCodes.TransmissionUnavailable, ("error", ex.Message)), ex);
                }

                if(response.StatusCode != HttpStatusCode.Conflict) {
                    return (response, requestSessionId);
                }

                string? sessionId = response.Headers.TryGetValues(SessionIdHeader, out IEnumerable<string>? values)
                    ? values.FirstOrDefault()
                    : null;
                response.Dispose();
                if(sessionId == null || attempt >= MaxSessionRetries) {
                    throw new TransmissionException(new LocalizedText(TextCodes.TransmissionSessionRejected), null);
                }

                state.SessionId = sessionId;
                if(verifiedSnapshot != null) {
                    throw new TransmissionException(new LocalizedText(TextCodes.TransmissionSessionRejected), null);
                }
            }
        }

        static HttpRequestMessage CreateRequest(TransmissionConnection connection, string body, string? sessionId) {
            HttpRequestMessage request = new(HttpMethod.Post, connection.Url) {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
            if(connection.User.Length > 0) {
                string credentials = Convert.ToBase64String(
                    Encoding.UTF8.GetBytes($"{connection.User}:{connection.Password}"));
                request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
            }

            if(sessionId != null) {
                request.Headers.Add(SessionIdHeader, sessionId);
            }

            return request;
        }

        static async Task<JsonElement> ReadResponseAsync(HttpResponseMessage response, CancellationToken cancellationToken) {
            if(!response.IsSuccessStatusCode) {
                throw new TransmissionException(StatusText(response.StatusCode), null);
            }

            try {
                string content = await response.Content.ReadAsStringAsync(cancellationToken);
                using JsonDocument document = JsonDocument.Parse(content);
                return document.RootElement.Clone();
            } catch(JsonException ex) {
                throw new TransmissionException(new LocalizedText(TextCodes.TransmissionInvalidResponse), ex);
            } catch(HttpRequestException ex) {
                throw new TransmissionException(new LocalizedText(TextCodes.TransmissionUnavailable, ("error", ex.Message)), ex);
            }
        }

        static LocalizedText StatusText(HttpStatusCode statusCode) {
            return statusCode switch {
                HttpStatusCode.Unauthorized => new LocalizedText(TextCodes.TransmissionUnauthorized),
                HttpStatusCode.Forbidden => new LocalizedText(TextCodes.TransmissionForbidden),
                _ => new LocalizedText(
                    TextCodes.TransmissionHttpStatus,
                    ("status", ((int)statusCode).ToString(CultureInfo.InvariantCulture)))
            };
        }

        TorrentSnapshot ReadTorrents(JsonElement torrents, TorrentFieldNames names) {
            List<TorrentDto> result = [];
            List<int> unreadable = [];
            foreach(JsonElement element in torrents.EnumerateArray()) {
                try {
                    result.Add(TorrentDtoBuilder.Build(element, names));
                } catch(Exception ex) when(ex is KeyNotFoundException or InvalidOperationException or FormatException
                    or ArgumentException) {
                    int id = ReadId(element, names);
                    unreadable.Add(id);
                    logger.LogWarning(ex, "Torrent entry {TorrentId} skipped: {Error}", id, ex.Message);
                }
            }

            return new TorrentSnapshot(result, unreadable);
        }

        static int ReadId(JsonElement element, TorrentFieldNames names) {
            if(element.ValueKind == JsonValueKind.Object
                && element.TryGetProperty(names.Id, out JsonElement id)
                && id.ValueKind == JsonValueKind.Number
                && id.TryGetInt32(out int value)) {
                return value;
            }

            throw new TransmissionException(new LocalizedText(TextCodes.TransmissionInvalidResponse), null);
        }
    }
}
