using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Stowage.Core.Settings;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;
using Stowage.Service.Tests.Support;
using Stowage.Service.Transmission;

namespace Stowage.Service.Tests.Transmission {
    [TestFixture]
    public class TransmissionRpcClientTests {
        const int TorrentId = 12;
        const string JsonRpcVersion = """{"jsonrpc":"2.0","result":{"version":"4.1.0 (a1b2c3d4e5)"},"id":1}""";
        const string LegacyVersion = """{"result":"success","arguments":{"version":"4.0.6 (38c164933e)"}}""";
        const string LegacyUnknownMethod = """{"result":"no method name","arguments":{}}""";
        const string LegacySuccess = """{"result":"success","arguments":{}}""";
        const string JsonRpcSuccess = """{"jsonrpc":"2.0","result":{},"id":1}""";

        const string LegacyTorrents = """
            {"result":"success","arguments":{"torrents":[
              {"id":12,"hashString":"9f3c1d2e4b5a69788796a5b4c3d2e1f001122334","name":"Severance.S02E03.1080p.WEB-DL",
               "downloadDir":"/downloads","status":6,"percentDone":1,"metadataPercentComplete":1,
               "addedDate":1763663400,"doneDate":1763668800,"uploadRatio":0.75,"labels":["series"],
               "trackers":[{"announce":"https://tracker.example.org:443/announce"}],
               "files":[{"name":"Severance.S02E03.1080p.WEB-DL/Severance.S02E03.mkv","length":2147483648,"bytesCompleted":2147483648},
                        {"name":"Severance.S02E03.1080p.WEB-DL/RARBG.txt","length":35,"bytesCompleted":0}],
               "fileStats":[{"wanted":true},{"wanted":false}]},
              {"id":13,"name":"Broken entry"}
            ]}}
            """;

        const string JsonRpcTorrents = """
            {"jsonrpc":"2.0","id":1,"result":{"torrents":[
              {"id":12,"hash_string":"9f3c1d2e4b5a69788796a5b4c3d2e1f001122334","name":"Severance.S02E03.1080p.WEB-DL",
               "download_dir":"/downloads","status":4,"percent_done":0.5,"metadata_percent_complete":1,
               "added_date":1763663400,"done_date":0,"upload_ratio":-1,"labels":[],
               "trackers":[{"announce":"udp://tracker.example.org:6969/announce"}],
               "files":[{"name":"Severance.S02E03.1080p.WEB-DL.mkv","length":1000,"bytes_completed":500}],
               "file_stats":[{"wanted":true}]}
            ]}}
            """;

        FakeHttpMessageHandler handler = null!;
        TransmissionSessionState state = null!;
        ListLogger<TransmissionRpcClient> logger = null!;
        TransmissionRpcClient client = null!;
        TransmissionConnection connection = null!;

        [SetUp]
        public void SetUp() {
            handler = new FakeHttpMessageHandler();
            state = new TransmissionSessionState();
            logger = new ListLogger<TransmissionRpcClient>();
            client = new TransmissionRpcClient(new HttpClient(handler), state, logger);
            connection = new TransmissionConnection("http://nas.local:9091/transmission/rpc", "", "");
            state.SwitchTo(connection);
        }

        [TearDown]
        public void TearDown() {
            handler.Dispose();
        }

        [Test]
        public async Task GetVersionAsync_JsonRpcServer_DetectsDialectOnceAndReturnsVersion_Test() {
            handler.Enqueue(HttpStatusCode.OK, JsonRpcVersion);
            handler.Enqueue(HttpStatusCode.OK, JsonRpcVersion);
            handler.Enqueue(HttpStatusCode.OK, JsonRpcVersion);

            string first = await client.GetVersionAsync(connection, CancellationToken.None);
            string second = await client.GetVersionAsync(connection, CancellationToken.None);

            Assert.That(first, Is.EqualTo("4.1.0 (a1b2c3d4e5)"));
            Assert.That(second, Is.EqualTo("4.1.0 (a1b2c3d4e5)"));
            Assert.That(handler.Requests.Count, Is.EqualTo(3));
            Assert.That(state.Dialect, Is.TypeOf<JsonRpcDialect>());
        }

        [Test]
        public async Task GetVersionAsync_LegacyServerAnswersWithoutJsonRpc_UsesLegacyDialect_Test() {
            handler.Enqueue(HttpStatusCode.OK, LegacyUnknownMethod);
            handler.Enqueue(HttpStatusCode.OK, LegacyVersion);

            string version = await client.GetVersionAsync(connection, CancellationToken.None);

            Assert.That(version, Is.EqualTo("4.0.6 (38c164933e)"));
            Assert.That(state.Dialect, Is.TypeOf<LegacyRpcDialect>());
            Assert.That(JsonDocument.Parse(handler.Requests[1].Body).RootElement.GetProperty("method").GetString(), Is.EqualTo("session-get"));
        }

        [Test]
        public async Task GetVersionAsync_LegacyServerAnswersBadRequest_UsesLegacyDialect_Test() {
            handler.Enqueue(HttpStatusCode.BadRequest, "");
            handler.Enqueue(HttpStatusCode.OK, LegacyVersion);

            string version = await client.GetVersionAsync(connection, CancellationToken.None);

            Assert.That(version, Is.EqualTo("4.0.6 (38c164933e)"));
            Assert.That(state.Dialect, Is.TypeOf<LegacyRpcDialect>());
        }

        [Test]
        public async Task GetTorrentsAsync_SessionConflict_RetriesWithReceivedSessionId_Test() {
            handler.Enqueue(HttpStatusCode.Conflict, "", "sess-4f1a");
            handler.Enqueue(HttpStatusCode.OK, JsonRpcVersion);
            handler.Enqueue(HttpStatusCode.OK, JsonRpcTorrents);

            IReadOnlyList<TorrentDto> torrents = (await client.GetTorrentsAsync(connection, CancellationToken.None)).Torrents;

            Assert.That(torrents.Count, Is.EqualTo(1));
            Assert.That(handler.Requests.Select(r => r.SessionId), Is.EqualTo(new string?[] { null, "sess-4f1a", "sess-4f1a" }));
        }

        [Test]
        public void GetTorrentsAsync_ConflictForever_FailsAfterThreeRetries_Test() {
            for(int index = 0; index < 5; index++) {
                handler.Enqueue(HttpStatusCode.Conflict, "", "sess-4f1a");
            }

            TransmissionException? exception = Assert.ThrowsAsync<TransmissionException>(
                () => client.GetTorrentsAsync(connection, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.TransmissionSessionRejected)));
            Assert.That(handler.Requests.Count, Is.EqualTo(4));
        }

        [Test]
        public async Task GetTorrentsAsync_LegacyServer_ReturnsMappedTorrentsAndSkipsBrokenEntry_Test() {
            state.Dialect = new LegacyRpcDialect();
            handler.Enqueue(HttpStatusCode.OK, LegacyTorrents);

            TorrentSnapshot snapshot = await client.GetTorrentsAsync(connection, CancellationToken.None);

            TorrentDto torrent = snapshot.Torrents.Single();
            Assert.That(snapshot.UnreadableIds, Is.EqualTo(new[] { 13 }));
            Assert.That(torrent.Id, Is.EqualTo(12));
            Assert.That(torrent.Hash, Is.EqualTo("9f3c1d2e4b5a69788796a5b4c3d2e1f001122334"));
            Assert.That(torrent.Name, Is.EqualTo("Severance.S02E03.1080p.WEB-DL"));
            Assert.That(torrent.DownloadDir, Is.EqualTo("/downloads"));
            Assert.That(torrent.Status, Is.EqualTo(TorrentStatus.Seeding));
            Assert.That(torrent.PercentDone, Is.EqualTo(1));
            Assert.That(torrent.AddedAt, Is.EqualTo(new DateTimeOffset(2025, 11, 20, 18, 30, 0, TimeSpan.Zero)));
            Assert.That(torrent.DoneAt, Is.EqualTo(new DateTimeOffset(2025, 11, 20, 20, 0, 0, TimeSpan.Zero)));
            Assert.That(torrent.UploadRatio, Is.EqualTo(0.75));
            Assert.That(torrent.Labels, Is.EqualTo(new[] { "series" }));
            Assert.That(torrent.TrackerHosts, Is.EqualTo(new[] { "tracker.example.org" }));
            Assert.That(torrent.Files, Is.EqualTo(new[] {
                new TorrentFileDto("Severance.S02E03.1080p.WEB-DL/Severance.S02E03.mkv", 2147483648, 2147483648, true),
                new TorrentFileDto("Severance.S02E03.1080p.WEB-DL/RARBG.txt", 35, 0, false)
            }));
            Assert.That(logger.Entries.Count, Is.EqualTo(1));
            Assert.That(logger.Entries[0].Level, Is.EqualTo(LogLevel.Warning));
            Assert.That(logger.Entries[0].Message, Does.StartWith("Torrent entry 13 skipped:"));
        }

        [Test]
        public void GetTorrentsAsync_EntryWithoutReadableId_ThrowsInvalidResponse_Test() {
            state.Dialect = new LegacyRpcDialect();
            handler.Enqueue(HttpStatusCode.OK, """{"result":"success","arguments":{"torrents":[{"id":"x","name":"Broken"}]}}""");

            TransmissionException? exception = Assert.ThrowsAsync<TransmissionException>(
                () => client.GetTorrentsAsync(connection, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.TransmissionInvalidResponse)));
        }

        [Test]
        public async Task GetTorrentsAsync_JsonRpcServer_ReturnsMappedTorrentInProgress_Test() {
            state.Dialect = new JsonRpcDialect();
            handler.Enqueue(HttpStatusCode.OK, JsonRpcTorrents);

            IReadOnlyList<TorrentDto> torrents = (await client.GetTorrentsAsync(connection, CancellationToken.None)).Torrents;

            TorrentDto torrent = torrents.Single();
            Assert.That(torrent.Status, Is.EqualTo(TorrentStatus.Downloading));
            Assert.That(torrent.DoneAt, Is.Null);
            Assert.That(torrent.UploadRatio, Is.EqualTo(-1));
            Assert.That(torrent.Labels, Is.Empty);
            Assert.That(torrent.Files, Is.EqualTo(new[] {
                new TorrentFileDto("Severance.S02E03.1080p.WEB-DL.mkv", 1000, 500, true)
            }));
            JsonElement request = JsonDocument.Parse(handler.Requests[0].Body).RootElement;
            Assert.That(request.GetProperty("jsonrpc").GetString(), Is.EqualTo("2.0"));
            Assert.That(request.GetProperty("method").GetString(), Is.EqualTo("torrent_get"));
            Assert.That(
                request.GetProperty("params").GetProperty("fields").EnumerateArray().Select(f => f.GetString()),
                Does.Contain("hash_string"));
        }

        [Test]
        public async Task GetTorrentsAsync_Credentials_SendsBasicAuthorization_Test() {
            connection = connection with { User = "transmission", Password = "p@ss:word" };
            state.SwitchTo(connection);
            state.Dialect = new LegacyRpcDialect();
            handler.Enqueue(HttpStatusCode.OK, """{"result":"success","arguments":{"torrents":[]}}""");

            await client.GetTorrentsAsync(connection, CancellationToken.None);

            Assert.That(
                handler.Requests.Single().Authorization,
                Is.EqualTo("Basic " + Convert.ToBase64String("transmission:p@ss:word"u8.ToArray())));
            Assert.That(handler.Requests.Single().Url, Is.EqualTo("http://nas.local:9091/transmission/rpc"));
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task GetTorrentAsync_TorrentHash_RequestsOnlyThatTorrent_Test(bool jsonRpc) {
            const string Hash = "9f3c1d2e4b5a69788796a5b4c3d2e1f001122334";
            state.Dialect = jsonRpc ? new JsonRpcDialect() : new LegacyRpcDialect();
            handler.Enqueue(HttpStatusCode.OK, jsonRpc ? JsonRpcTorrents : LegacyTorrents);

            TorrentSnapshot snapshot = await client.GetTorrentAsync(connection, Hash, CancellationToken.None);

            JsonElement request = JsonDocument.Parse(handler.Requests.Single().Body).RootElement;
            JsonElement arguments = request.GetProperty(jsonRpc ? "params" : "arguments");
            Assert.That(arguments.GetProperty("ids").EnumerateArray().Select(id => id.GetString()), Is.EqualTo(new[] { Hash }));
            Assert.That(snapshot.Torrents.Single().Hash, Is.EqualTo(Hash));
        }

        [Test]
        public async Task RemoveWithDataAsync_JsonRpc_SendsIdAndDeleteLocalData_Test() {
            state.Dialect = new JsonRpcDialect();
            handler.Enqueue(HttpStatusCode.OK, JsonRpcSuccess);

            await client.RemoveWithDataAsync(connection, TorrentId, new TorrentSnapshot([], []) { SessionId = "verified-session" }, CancellationToken.None);

            JsonElement request = JsonDocument.Parse(handler.Requests.Single().Body).RootElement;
            Assert.That(request.GetProperty("method").GetString(), Is.EqualTo("torrent_remove"));
            JsonElement parameters = request.GetProperty("params");
            Assert.That(parameters.GetProperty("ids").EnumerateArray().Select(i => i.GetInt32()), Is.EqualTo(new[] { TorrentId }));
            Assert.That(parameters.GetProperty("delete_local_data").GetBoolean(), Is.True);
        }

        [Test]
        public async Task RemoveWithDataAsync_Legacy_SendsIdAndDeleteLocalData_Test() {
            state.Dialect = new LegacyRpcDialect();
            handler.Enqueue(HttpStatusCode.OK, LegacySuccess);

            await client.RemoveWithDataAsync(connection, TorrentId, new TorrentSnapshot([], []) { SessionId = "verified-session" }, CancellationToken.None);

            JsonElement request = JsonDocument.Parse(handler.Requests.Single().Body).RootElement;
            Assert.That(request.GetProperty("method").GetString(), Is.EqualTo("torrent-remove"));
            JsonElement arguments = request.GetProperty("arguments");
            Assert.That(arguments.GetProperty("ids").EnumerateArray().Select(i => i.GetInt32()), Is.EqualTo(new[] { TorrentId }));
            Assert.That(arguments.GetProperty("delete-local-data").GetBoolean(), Is.True);
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task RemoveWithDataAsync_SessionChangedSinceSnapshot_DoesNotResend_Test(bool jsonRpc) {
            state.Dialect = jsonRpc ? new JsonRpcDialect() : new LegacyRpcDialect();
            state.SessionId = "verified-session";
            handler.Enqueue(HttpStatusCode.OK, jsonRpc ? JsonRpcTorrents : LegacyTorrents);
            TorrentSnapshot snapshot = await client.GetTorrentsAsync(connection, CancellationToken.None);
            state.SessionId = "new-session";
            handler.Enqueue(HttpStatusCode.Conflict, "", "new-session");

            TransmissionException? exception = Assert.ThrowsAsync<TransmissionException>(
                () => client.RemoveWithDataAsync(connection, TorrentId, snapshot, CancellationToken.None));

            Assert.That(exception!.Text.Code, Is.EqualTo(TextCodes.TransmissionSessionRejected));
            Assert.That(handler.Requests, Has.Count.EqualTo(2));
            Assert.That(handler.Requests.Last().SessionId, Is.EqualTo("verified-session"));
            Assert.That(state.SessionId, Is.EqualTo("new-session"));
        }

        [Test]
        public void RemoveWithDataAsync_SnapshotHasNoSession_DoesNotSendRequest_Test() {
            TransmissionException? exception = Assert.ThrowsAsync<TransmissionException>(
                () => client.RemoveWithDataAsync(connection, TorrentId, new TorrentSnapshot([], []), CancellationToken.None));

            Assert.That(exception!.Text.Code, Is.EqualTo(TextCodes.TransmissionSessionRejected));
            Assert.That(handler.Requests, Is.Empty);
        }

        [Test]
        public void RemoveWithDataAsync_LegacyRejects_ThrowsWithResult_Test() {
            state.Dialect = new LegacyRpcDialect();
            handler.Enqueue(HttpStatusCode.OK, """{"result":"torrent not found","arguments":{}}""");

            TransmissionException? exception = Assert.ThrowsAsync<TransmissionException>(
                () => client.RemoveWithDataAsync(connection, TorrentId, new TorrentSnapshot([], []) { SessionId = "verified-session" }, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.TransmissionRejected, ("error", "torrent not found"))));
        }

        [Test]
        public void GetTorrentsAsync_JsonRpcError_ThrowsWithErrorMessage_Test() {
            state.Dialect = new JsonRpcDialect();
            handler.Enqueue(HttpStatusCode.OK, """{"jsonrpc":"2.0","error":{"code":-32601,"message":"method not found"},"id":1}""");

            TransmissionException? exception = Assert.ThrowsAsync<TransmissionException>(
                () => client.GetTorrentsAsync(connection, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.TransmissionRejected, ("error", "method not found"))));
        }

        [TestCase(HttpStatusCode.Unauthorized, TextCodes.TransmissionUnauthorized)]
        [TestCase(HttpStatusCode.Forbidden, TextCodes.TransmissionForbidden)]
        public void GetVersionAsync_AuthErrorStatus_ThrowsHint_Test(HttpStatusCode status, string code) {
            handler.Enqueue(status, "");

            TransmissionException? exception = Assert.ThrowsAsync<TransmissionException>(
                () => client.GetVersionAsync(connection, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(code)));
        }

        [TestCase(HttpStatusCode.InternalServerError, "500")]
        [TestCase(HttpStatusCode.MisdirectedRequest, "421")]
        public void GetVersionAsync_OtherErrorStatus_ThrowsStatusCode_Test(HttpStatusCode status, string code) {
            handler.Enqueue(status, "");

            TransmissionException? exception = Assert.ThrowsAsync<TransmissionException>(
                () => client.GetVersionAsync(connection, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.TransmissionHttpStatus, ("status", code))));
            Assert.That(exception.Message, Is.EqualTo($"Transmission returned HTTP {code}."));
        }

        [Test]
        public void GetVersionAsync_ConnectionRefused_ThrowsUnavailable_Test() {
            handler.EnqueueFailure(new HttpRequestException("Connection refused"));

            TransmissionException? exception = Assert.ThrowsAsync<TransmissionException>(
                () => client.GetVersionAsync(connection, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.TransmissionUnavailable, ("error", "Connection refused"))));
        }

        [Test]
        public void GetVersionAsync_Timeout_ThrowsUnavailable_Test() {
            handler.EnqueueFailure(new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout of 30 seconds elapsing."));

            TransmissionException? exception = Assert.ThrowsAsync<TransmissionException>(
                () => client.GetVersionAsync(connection, CancellationToken.None));

            Assert.That(
                exception!.Text,
                Is.EqualTo(new LocalizedText(
                    TextCodes.TransmissionUnavailable,
                    ("error", "The request was canceled due to the configured HttpClient.Timeout of 30 seconds elapsing."))));
        }

        [Test]
        public void GetVersionAsync_CallerCancelled_ThrowsOperationCanceled_Test() {
            using CancellationTokenSource source = new();
            source.Cancel();

            Assert.CatchAsync<OperationCanceledException>(() => client.GetVersionAsync(connection, source.Token));
        }

        [Test]
        public void GetVersionAsync_NotJson_ThrowsInvalidResponse_Test() {
            handler.Enqueue(HttpStatusCode.OK, "<html>not transmission</html>");

            TransmissionException? exception = Assert.ThrowsAsync<TransmissionException>(
                () => client.GetVersionAsync(connection, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.TransmissionInvalidResponse)));
        }

        [Test]
        public void GetTorrentsAsync_ResponseWithoutTorrentsArray_ThrowsInvalidResponse_Test() {
            state.Dialect = new LegacyRpcDialect();
            handler.Enqueue(HttpStatusCode.OK, """{"result":"success","arguments":{}}""");

            TransmissionException? exception = Assert.ThrowsAsync<TransmissionException>(
                () => client.GetTorrentsAsync(connection, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.TransmissionInvalidResponse)));
        }

        [Test]
        public void GetTorrentsAsync_RequestFails_ResetsDialect_Test() {
            state.Dialect = new LegacyRpcDialect();
            handler.Enqueue(HttpStatusCode.InternalServerError, "");

            Assert.ThrowsAsync<TransmissionException>(() => client.GetTorrentsAsync(connection, CancellationToken.None));

            Assert.That(state.Dialect, Is.Null);
        }

        [Test]
        public async Task GetVersionAsync_AfterFailure_DetectsDialectAgain_Test() {
            state.Dialect = new LegacyRpcDialect();
            handler.Enqueue(HttpStatusCode.InternalServerError, "");
            handler.Enqueue(HttpStatusCode.OK, JsonRpcVersion);
            handler.Enqueue(HttpStatusCode.OK, JsonRpcVersion);
            Assert.ThrowsAsync<TransmissionException>(() => client.GetVersionAsync(connection, CancellationToken.None));

            string version = await client.GetVersionAsync(connection, CancellationToken.None);

            Assert.That(version, Is.EqualTo("4.1.0 (a1b2c3d4e5)"));
            Assert.That(state.Dialect, Is.TypeOf<JsonRpcDialect>());
            Assert.That(handler.Requests.Count, Is.EqualTo(3));
            Assert.That(JsonDocument.Parse(handler.Requests[1].Body).RootElement.GetProperty("jsonrpc").GetString(), Is.EqualTo("2.0"));
        }

        [Test]
        public void GetTorrentsAsync_EmptyUrl_ThrowsWithoutAnyRequest_Test() {
            TransmissionException? exception = Assert.ThrowsAsync<TransmissionException>(
                () => client.GetTorrentsAsync(new TransmissionConnection("", "", ""), CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.TransmissionUrlNotSet)));
            Assert.That(handler.Requests, Is.Empty);
        }

        [Test]
        public async Task GetVersionAsync_ConnectionArgument_SendsToItsUrlWithoutAuthorization_Test() {
            TransmissionConnection other = new("http://192.168.1.47:9091/tr/rpc", "", "");
            handler.Enqueue(HttpStatusCode.OK, JsonRpcVersion);
            handler.Enqueue(HttpStatusCode.OK, JsonRpcVersion);

            await client.GetVersionAsync(other, CancellationToken.None);

            Assert.That(handler.Requests.Select(r => r.Url), Is.All.EqualTo("http://192.168.1.47:9091/tr/rpc"));
            Assert.That(handler.Requests.Select(r => r.Authorization), Is.All.Null);
        }

        [Test]
        public async Task GetVersionAsync_SameConnection_KeepsDialectAndSessionId_Test() {
            handler.Enqueue(HttpStatusCode.Conflict, "", "sess-4f1a");
            handler.Enqueue(HttpStatusCode.OK, JsonRpcVersion);
            handler.Enqueue(HttpStatusCode.OK, JsonRpcVersion);
            handler.Enqueue(HttpStatusCode.OK, JsonRpcVersion);

            await client.GetVersionAsync(connection, CancellationToken.None);
            await client.GetVersionAsync(connection with { Password = "changed" }, CancellationToken.None);

            Assert.That(
                handler.Requests.Select(r => r.SessionId),
                Is.EqualTo(new string?[] { null, "sess-4f1a", "sess-4f1a", "sess-4f1a" }));
            Assert.That(state.Dialect, Is.TypeOf<JsonRpcDialect>());
        }

        [Test]
        public async Task GetVersionAsync_AnotherUrl_ResetsDialectAndSessionId_Test() {
            handler.Enqueue(HttpStatusCode.Conflict, "", "sess-4f1a");
            handler.Enqueue(HttpStatusCode.OK, JsonRpcVersion);
            handler.Enqueue(HttpStatusCode.OK, JsonRpcVersion);
            handler.Enqueue(HttpStatusCode.OK, LegacyUnknownMethod);
            handler.Enqueue(HttpStatusCode.OK, LegacyVersion);
            await client.GetVersionAsync(connection, CancellationToken.None);

            string version = await client.GetVersionAsync(
                connection with { Url = "http://192.168.1.47:9091/transmission/rpc" },
                CancellationToken.None);

            Assert.That(version, Is.EqualTo("4.0.6 (38c164933e)"));
            Assert.That(state.Dialect, Is.TypeOf<LegacyRpcDialect>());
            Assert.That(handler.Requests[3].SessionId, Is.Null);
            Assert.That(
                JsonDocument.Parse(handler.Requests[3].Body).RootElement.GetProperty("jsonrpc").GetString(),
                Is.EqualTo("2.0"));
        }

        [Test]
        public async Task GetVersionAsync_AnotherUser_ResetsDialectAndSessionId_Test() {
            handler.Enqueue(HttpStatusCode.Conflict, "", "sess-4f1a");
            handler.Enqueue(HttpStatusCode.OK, JsonRpcVersion);
            handler.Enqueue(HttpStatusCode.OK, JsonRpcVersion);
            handler.Enqueue(HttpStatusCode.OK, JsonRpcVersion);
            handler.Enqueue(HttpStatusCode.OK, JsonRpcVersion);
            await client.GetVersionAsync(connection, CancellationToken.None);

            await client.GetVersionAsync(connection with { User = "media", Password = "s3cret" }, CancellationToken.None);

            Assert.That(handler.Requests.Count, Is.EqualTo(5));
            Assert.That(handler.Requests[3].SessionId, Is.Null);
        }
    }
}
