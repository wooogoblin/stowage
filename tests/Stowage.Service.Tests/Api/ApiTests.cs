using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Stowage.Core;
using Stowage.Core.Journal;
using Stowage.Core.Placements;
using Stowage.Core.Settings;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;
using Stowage.Service.Tests.Support;

namespace Stowage.Service.Tests.Api {
    [TestFixture]
    public class ApiTests {
        static readonly LocalizedText ConnectionRefused = new(TextCodes.TransmissionUnavailable, ("error", "Connection refused"));

        StowageFactory factory = null!;
        HttpClient client = null!;

        [SetUp]
        public void SetUp() {
            factory = new StowageFactory();
            client = factory.CreateStowageClient();
        }

        [TearDown]
        public void TearDown() {
            client.Dispose();
            factory.Dispose();
        }

        [Test]
        public async Task GetHealth_WithoutLogin_ReturnsHealthyAndVersion_Test() {
            HttpResponseMessage response = await client.GetAsync("/api/health");
            JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body.GetProperty("status").GetString(), Is.EqualTo("healthy"));
            Assert.That(body.GetProperty("version").GetString(), Is.EqualTo(AppVersion.Current).And.Not.Empty);
        }

        [Test]
        public async Task GetStatus_WithoutLogin_Returns401_Test() {
            HttpResponseMessage response = await client.GetAsync("/api/status");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(response.Headers.Location, Is.Null);
        }

        [Test]
        public async Task Login_WrongPassword_Returns401AndNoCookie_Test() {
            HttpResponseMessage response = await Login("wrong");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
            Assert.That(response.Headers.Contains("Set-Cookie"), Is.False);
        }

        [Test]
        public async Task Login_WrongPassword_LogsWarningWithClientIpv4_Test() {
            await Login("wrong");

            Assert.That(factory.AuthLog.Entries, Is.EqualTo(new[] {
                (LogLevel.Warning, "Failed login from 203.0.113.7")
            }));
        }

        [Test]
        public async Task Login_CorrectPassword_LogsInformationWithClientIpv4_Test() {
            await Login(StowageFactory.AdminPassword);

            Assert.That(factory.AuthLog.Entries, Is.EqualTo(new[] {
                (LogLevel.Information, "Successful login from 203.0.113.7")
            }));
        }

        [Test]
        public async Task Login_CorrectPassword_SetsStrictHttpOnlyCookieAndOpensApi_Test() {
            HttpResponseMessage login = await Login(StowageFactory.AdminPassword);
            HttpResponseMessage me = await client.GetAsync("/api/auth/me");

            string cookie = login.Headers.GetValues("Set-Cookie").Single().ToLowerInvariant();
            Assert.That(login.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(cookie, Does.Contain("httponly"));
            Assert.That(cookie, Does.Contain("samesite=strict"));
            Assert.That(me.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
        }

        [Test]
        public async Task Logout_AfterLogin_ClosesSession_Test() {
            await Login(StowageFactory.AdminPassword);

            HttpResponseMessage logout = await client.PostAsync("/api/auth/logout", null);
            HttpResponseMessage me = await client.GetAsync("/api/auth/me");

            Assert.That(logout.StatusCode, Is.EqualTo(HttpStatusCode.NoContent));
            Assert.That(me.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }

        [Test]
        public async Task Login_SixthAttemptWithinMinute_Returns429_Test() {
            List<HttpStatusCode> codes = [];
            for(int attempt = 0; attempt < 6; attempt++) {
                codes.Add((await Login("wrong")).StatusCode);
            }

            Assert.That(codes, Is.EqualTo(new[] {
                HttpStatusCode.Unauthorized,
                HttpStatusCode.Unauthorized,
                HttpStatusCode.Unauthorized,
                HttpStatusCode.Unauthorized,
                HttpStatusCode.Unauthorized,
                HttpStatusCode.TooManyRequests
            }));
        }

        [Test]
        public async Task Login_WithoutCsrfHeader_Returns403_Test() {
            using HttpClient withoutHeader = factory.CreateStowageClient(false);

            HttpResponseMessage response = await withoutHeader.PostAsJsonAsync("/api/auth/login", new { password = StowageFactory.AdminPassword });

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        }

        [Test]
        public async Task Scan_LoggedInWithoutCsrfHeader_Returns403UntilHeaderIsSent_Test() {
            using HttpClient withoutHeader = factory.CreateStowageClient(false);
            using HttpRequestMessage login = new(HttpMethod.Post, "/api/auth/login") {
                Content = JsonContent.Create(new { password = StowageFactory.AdminPassword })
            };
            login.Headers.Add("X-Stowage-Request", "1");
            await withoutHeader.SendAsync(login);

            HttpResponseMessage rejected = await withoutHeader.PostAsync("/api/scan", null);
            using HttpRequestMessage scan = new(HttpMethod.Post, "/api/scan");
            scan.Headers.Add("X-Stowage-Request", "1");
            HttpResponseMessage accepted = await withoutHeader.SendAsync(scan);

            Assert.That(rejected.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(accepted.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
        }

        [Test]
        public async Task GetStatus_LoggedIn_ReturnsModeAndCountsByStatusName_Test() {
            await Login(StowageFactory.AdminPassword);

            JsonElement status = await GetJson("/api/status");

            Assert.That(status.GetProperty("mode").GetString(), Is.EqualTo("DryRun"));
            Assert.That(status.GetProperty("transmission").GetProperty("connected").GetBoolean(), Is.False);
            Assert.That(status.GetProperty("lastScanAt").ValueKind, Is.EqualTo(JsonValueKind.Null));
            Assert.That(
                status.GetProperty("counts").EnumerateObject().Select(p => p.Name),
                Is.EqualTo(Enum.GetNames<PlacementStatus>()));
        }

        [Test]
        public async Task GetSettings_Fresh_ReturnsDefaultsWithCamelCaseAndStringEnums_Test() {
            await Login(StowageFactory.AdminPassword);

            JsonElement settings = await GetJson("/api/settings");

            Assert.That(settings.GetProperty("revision").GetInt32(), Is.EqualTo(0));
            Assert.That(settings.GetProperty("mode").GetString(), Is.EqualTo("DryRun"));
            Assert.That(settings.GetProperty("pathMapping").GetProperty("librarySourceDir").GetString(), Is.EqualTo("Downloads"));
            Assert.That(settings.GetProperty("categories")[0].GetProperty("layout").GetString(), Is.EqualTo("Template"));
            Assert.That(
                settings.GetProperty("transmission").GetRawText(),
                Is.EqualTo("""{"url":"","user":"","password":""}"""));
        }

        [Test]
        public async Task PutSettings_InvalidPollInterval_Returns400WithFieldErrors_Test() {
            await Login(StowageFactory.AdminPassword);
            StowageSettings invalid = (await GetSettings()) with { PollIntervalSeconds = 1 };
            IReadOnlyList<ValidationError> expected = StowageSettingsValidator.Validate(invalid);

            HttpResponseMessage response = await client.PutAsJsonAsync("/api/settings", invalid, StowageJson.Options);

            JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(expected.Count, Is.EqualTo(1));
            Assert.That(body.GetProperty("errors").GetArrayLength(), Is.EqualTo(1));
            Assert.That(body.GetProperty("errors")[0].GetProperty("field").GetString(), Is.EqualTo(expected[0].Field));
            Assert.That(
                body.GetProperty("errors")[0].GetRawText(),
                Is.EqualTo("""{"field":"pollIntervalSeconds","code":"pollIntervalRange","args":{},"message":"Poll interval must be between 10 and 3600 seconds."}"""));
            Assert.That(expected[0].Text, Is.EqualTo(new LocalizedText(TextCodes.PollIntervalRange)));
        }

        [Test]
        public async Task PutSettings_StaleRevision_Returns409_Test() {
            await Login(StowageFactory.AdminPassword);
            StowageSettings initial = await GetSettings();
            HttpResponseMessage first = await client.PutAsJsonAsync(
                "/api/settings",
                initial with { PollIntervalSeconds = 120 },
                StowageJson.Options);

            HttpResponseMessage second = await client.PutAsJsonAsync(
                "/api/settings",
                initial with { PollIntervalSeconds = 300 },
                StowageJson.Options);

            StowageSettings saved = (await first.Content.ReadFromJsonAsync<StowageSettings>(StowageJson.Options))!;
            JsonElement body = await second.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(saved.Revision, Is.EqualTo(1));
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(
                body.GetRawText(),
                Is.EqualTo("""{"code":"settingsConflict","args":{},"message":"Settings were changed in another tab."}"""));
        }

        [Test]
        public async Task ExportAndImportSettings_RoundTrip_AppliesImportedSettings_Test() {
            await Login(StowageFactory.AdminPassword);
            StowageSettings initial = await GetSettings();
            await client.PutAsJsonAsync("/api/settings", initial with { RetentionDays = 45 }, StowageJson.Options);

            HttpResponseMessage export = await client.GetAsync("/api/settings/export");
            string exported = await export.Content.ReadAsStringAsync();
            StowageSettings current = await GetSettings();
            await client.PutAsJsonAsync("/api/settings", current with { RetentionDays = 10 }, StowageJson.Options);
            HttpResponseMessage import = await client.PostAsync(
                "/api/settings/import",
                new StringContent(exported, Encoding.UTF8, "application/json"));

            StowageSettings imported = (await import.Content.ReadFromJsonAsync<StowageSettings>(StowageJson.Options))!;
            Assert.That(export.Content.Headers.ContentDisposition!.FileName, Is.EqualTo("stowage-settings.json"));
            Assert.That(JsonDocument.Parse(exported).RootElement.TryGetProperty("revision", out _), Is.False);
            Assert.That(import.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(imported.RetentionDays, Is.EqualTo(45));
            Assert.That(imported.Revision, Is.EqualTo(3));
        }

        [Test]
        public async Task ImportSettings_NotSettings_Returns400_Test() {
            await Login(StowageFactory.AdminPassword);

            HttpResponseMessage response = await client.PostAsync(
                "/api/settings/import",
                new StringContent("""{"mode":"Turbo"}""", Encoding.UTF8, "application/json"));

            JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(body.GetProperty("errors")[0].GetProperty("field").GetString(), Is.EqualTo(""));
        }

        [Test]
        public async Task PutSettings_WithPassword_NeverReturnsPassword_Test() {
            await Login(StowageFactory.AdminPassword);
            StowageSettings edited = (await GetSettings()) with {
                Transmission = new TransmissionConnection("192.168.1.47:9091", "media", "s3cret-rpc")
            };

            HttpResponseMessage response = await client.PutAsJsonAsync("/api/settings", edited, StowageJson.Options);

            string saved = await response.Content.ReadAsStringAsync();
            string loaded = await client.GetStringAsync("/api/settings");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(saved, Does.Not.Contain("s3cret-rpc"));
            Assert.That(loaded, Does.Not.Contain("s3cret-rpc"));
            Assert.That(
                JsonDocument.Parse(loaded).RootElement.GetProperty("transmission").GetRawText(),
                Is.EqualTo("""{"url":"http://192.168.1.47:9091/transmission/rpc","user":"media","password":null}"""));
        }

        [Test]
        public async Task PutSettings_NullPassword_KeepsSavedPasswordForConnectionTest_Test() {
            await Login(StowageFactory.AdminPassword);
            factory.Transmission
                .Setup(t => t.GetVersionAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync("4.1.4");
            StowageSettings initial = await GetSettings();
            await client.PutAsJsonAsync(
                "/api/settings",
                initial with { Transmission = new TransmissionConnection("http://nas.local:9091", "media", "s3cret-rpc") },
                StowageJson.Options);
            StowageSettings current = await GetSettings();
            HttpResponseMessage resave = await client.PutAsJsonAsync(
                "/api/settings",
                current with { RetentionDays = 30 },
                StowageJson.Options);

            HttpResponseMessage response = await client.PostAsJsonAsync(
                "/api/settings/transmission/test",
                new { url = "http://nas.local:9091", user = "media", password = (string?)null });

            Assert.That(resave.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            factory.Transmission.Verify(
                t => t.GetVersionAsync(
                    new TransmissionConnection("http://nas.local:9091/transmission/rpc", "media", "s3cret-rpc"),
                    It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Test]
        public async Task TestTransmission_Reachable_Returns200WithOkAndVersion_Test() {
            await Login(StowageFactory.AdminPassword);
            factory.Transmission
                .Setup(t => t.GetVersionAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync("4.1.4");

            HttpResponseMessage response = await client.PostAsJsonAsync(
                "/api/settings/transmission/test",
                new { url = "192.168.1.47:9091", user = "", password = "" });

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("""{"ok":true,"text":{"code":"transmissionVersion","args":{"version":"4.1.4"},"message":"Connected, Transmission 4.1.4"}}"""));
            Assert.That((await GetSettings()).Revision, Is.EqualTo(0));
        }

        [Test]
        public async Task TestTransmission_Unreachable_Returns200WithError_Test() {
            await Login(StowageFactory.AdminPassword);
            factory.Transmission
                .Setup(t => t.GetVersionAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TransmissionException(ConnectionRefused, null));

            HttpResponseMessage response = await client.PostAsJsonAsync(
                "/api/settings/transmission/test",
                new { url = "http://unreachable:9091", user = "", password = "" });

            JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body.GetProperty("ok").GetBoolean(), Is.False);
            Assert.That(body.GetProperty("text").GetProperty("code").GetString(), Is.EqualTo(TextCodes.TransmissionUnavailable));
            Assert.That(
                body.GetProperty("text").GetProperty("message").GetString(),
                Is.EqualTo("Transmission is unavailable: Connection refused"));
        }

        [Test]
        public async Task TestTransmission_InvalidUrl_Returns400WithUrlError_Test() {
            await Login(StowageFactory.AdminPassword);

            HttpResponseMessage response = await client.PostAsJsonAsync(
                "/api/settings/transmission/test",
                new { url = "ftp://nas.local/transmission/rpc", user = "", password = "" });

            JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(body.GetProperty("errors").GetArrayLength(), Is.EqualTo(1));
            Assert.That(body.GetProperty("errors")[0].GetProperty("field").GetString(), Is.EqualTo("transmission.url"));
        }

        [Test]
        public async Task ExportSettings_SavedPassword_ExportsNullPassword_Test() {
            await Login(StowageFactory.AdminPassword);
            await client.PutAsJsonAsync(
                "/api/settings",
                (await GetSettings()) with { Transmission = new TransmissionConnection("http://nas.local:9091", "media", "s3cret-rpc") },
                StowageJson.Options);

            string exported = await client.GetStringAsync("/api/settings/export");

            Assert.That(exported, Does.Not.Contain("s3cret-rpc"));
            Assert.That(
                JsonDocument.Parse(exported).RootElement.GetProperty("transmission").GetProperty("password").ValueKind,
                Is.EqualTo(JsonValueKind.Null));
        }

        [Test]
        public async Task PostCommand_PlannedPlacementInApprovalMode_Returns202AndShowsQueuedCommand_Test() {
            await Login(StowageFactory.AdminPassword);
            await client.PutAsJsonAsync("/api/settings", (await GetSettings()) with { Mode = ProcessingMode.Approval }, StowageJson.Options);
            Placement placement = await SeedPlacement("Severance.S02E03.1080p.WEB-DL", PlacementStatus.Planned);

            HttpResponseMessage response = await client.PostAsJsonAsync(
                $"/api/placements/{placement.Id}/commands",
                new { kind = "Approve", planVersion = placement.GetPlanVersion() });
            JsonElement detail = await GetJson($"/api/placements/{placement.Id}");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
            Assert.That(detail.GetProperty("queuedCommand").GetString(), Is.EqualTo("Approve"));
            Assert.That(detail.GetProperty("status").GetString(), Is.EqualTo("Planned"));
            Assert.That(detail.GetProperty("files").GetArrayLength(), Is.EqualTo(2));
            Assert.That(detail.GetProperty("skippedFiles")[0].GetProperty("reason").GetString(), Is.EqualTo("Extra"));
        }

        [Test]
        public async Task PostCommand_UnavailableAction_Returns400WithText_Test() {
            await Login(StowageFactory.AdminPassword);
            Placement placement = await SeedPlacement("Severance.S02E03.1080p.WEB-DL", PlacementStatus.Planned);

            HttpResponseMessage response = await client.PostAsJsonAsync(
                $"/api/placements/{placement.Id}/commands",
                new { kind = "Rollback" });

            JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(body.GetProperty("errors")[0].GetProperty("field").GetString(), Is.EqualTo("kind"));
            Assert.That(body.GetProperty("errors")[0].GetProperty("code").GetString(), Is.EqualTo(TextCodes.ActionUnavailable));
            Assert.That(
                body.GetProperty("errors")[0].GetProperty("nested").GetProperty("action").GetRawText(),
                Is.EqualTo("""{"code":"commandRollback","args":{},"message":"Roll back"}"""));
            Assert.That(
                body.GetProperty("errors")[0].GetProperty("message").GetString(),
                Is.EqualTo("Action \"Roll back\" is not available for a torrent in status \"Awaiting approval\""));
        }

        [Test]
        public async Task PostCommand_UnknownPlacement_Returns404_Test() {
            await Login(StowageFactory.AdminPassword);

            HttpResponseMessage response = await client.PostAsJsonAsync(
                $"/api/placements/{Guid.NewGuid()}/commands",
                new { kind = "Ignore" });
            HttpResponseMessage detail = await client.GetAsync($"/api/placements/{Guid.NewGuid()}");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.That(detail.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }

        [Test]
        public async Task ApproveAll_TwoPlannedPlacements_Returns202WithCount_Test() {
            await Login(StowageFactory.AdminPassword);
            await client.PutAsJsonAsync("/api/settings", (await GetSettings()) with { Mode = ProcessingMode.Approval }, StowageJson.Options);
            Placement first = await SeedPlacement("Severance.S02E03.1080p.WEB-DL", PlacementStatus.Planned, "a1");
            Placement second = await SeedPlacement("Dune.Part.Two.2024.2160p", PlacementStatus.Planned, "a2");
            await SeedPlacement("Andor.S02E01.1080p", PlacementStatus.Failed, "a3");

            Dictionary<Guid, Guid> versions = new() {
                [first.Id] = first.GetPlanVersion()!.Value,
                [second.Id] = second.GetPlanVersion()!.Value
            };
            HttpResponseMessage response = await client.PostAsJsonAsync("/api/placements/approve-all", versions);

            JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Accepted));
            Assert.That(body.GetProperty("count").GetInt32(), Is.EqualTo(2));
        }

        [Test]
        public async Task ApproveAll_NoBody_ReturnsUnsupportedMediaType_Test() {
            await Login(StowageFactory.AdminPassword);

            HttpResponseMessage response = await client.PostAsync("/api/placements/approve-all", null);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.UnsupportedMediaType));
        }

        [Test]
        public async Task PreviewRules_TransmissionUnavailable_Returns502WithMessage_Test() {
            await Login(StowageFactory.AdminPassword);
            factory.Transmission
                .Setup(t => t.GetTorrentsAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TransmissionException(ConnectionRefused, null));

            HttpResponseMessage response = await client.PostAsJsonAsync("/api/preview/rules", new { rules = Array.Empty<object>() });

            JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadGateway));
            Assert.That(body.GetProperty("errors").GetArrayLength(), Is.EqualTo(1));
            Assert.That(body.GetProperty("errors")[0].GetProperty("field").GetString(), Is.EqualTo(""));
            Assert.That(
                body.GetProperty("errors")[0].GetProperty("message").GetString(),
                Is.EqualTo("Transmission is unavailable: Connection refused"));
        }

        [Test]
        public async Task Preview_HypotheticalFileName_ReturnsClassification_Test() {
            await Login(StowageFactory.AdminPassword);

            HttpResponseMessage response = await client.PostAsJsonAsync("/api/preview", new { fileName = "Severance.S02E03.1080p.mkv" });

            JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(body.GetProperty("classification").GetProperty("ruleName").GetString(), Is.EqualTo("TV episode by season number"));
        }

        [Test]
        public async Task GetSettings_FirstRun_ReturnsFourDefaultCategoriesWithPresets_Test() {
            await Login(StowageFactory.AdminPassword);

            StowageSettings settings = await GetSettings();

            Assert.That(settings.Categories.Select(c => c.Name), Is.EqualTo(new[] { "TV Shows", "Movies", "Music", "Books" }));
            Assert.That(settings.Categories[2].Template, Is.EqualTo("{artist}/{year} - {album}"));
            Assert.That(settings.Categories[2].NameMismatchPolicy, Is.EqualTo(NameMismatchPolicy.PreserveStructure));
            Assert.That(settings.Categories[2].KeepSubfolders, Is.True);
        }

        [Test]
        public async Task Preview_NameMismatchWithPreserveStructure_ReturnsPlanWithWarning_Test() {
            await Login(StowageFactory.AdminPassword);
            Category music = (await GetSettings()).Categories[2] with {
                Destination = "Music",
                NameMismatchPolicy = NameMismatchPolicy.PreserveStructure
            };

            HttpResponseMessage response = await client.PostAsJsonAsync(
                "/api/preview",
                new { fileName = "Artist – 1984 – Album", categoryId = music.Id, draftCategory = music },
                StowageJson.Options);

            JsonElement plan = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("plan");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(
                plan.GetProperty("warning").GetRawText(),
                Is.EqualTo(
                    """{"code":"nameMismatch","args":{"category":"Music","count":"1"},"message":"Names did not match the pattern of category \"Music\": 1 file(s) placed as in the torrent."}"""));
            Assert.That(
                plan.GetProperty("files")[0].GetProperty("destination").GetString(),
                Is.EqualTo("Music/Artist – 1984 – Album"));
        }

        [Test]
        public async Task Preview_NothingToPreview_Returns400_Test() {
            await Login(StowageFactory.AdminPassword);

            HttpResponseMessage response = await client.PostAsJsonAsync("/api/preview", new { });

            JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(body.GetProperty("errors")[0].GetProperty("message").GetString(), Is.EqualTo("Pick a torrent or enter a file name"));
        }

        [Test]
        public async Task GetDiagnostics_TransmissionDown_ReportsMessageAndMissingSource_Test() {
            await Login(StowageFactory.AdminPassword);
            factory.Transmission
                .Setup(t => t.GetVersionAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TransmissionException(new LocalizedText(TextCodes.TransmissionUnauthorized), null));

            JsonElement diagnostics = await GetJson("/api/diagnostics");

            Assert.That(diagnostics.GetProperty("transmission").GetProperty("ok").GetBoolean(), Is.False);
            Assert.That(
                diagnostics.GetProperty("transmission").GetProperty("text").GetProperty("message").GetString(),
                Is.EqualTo("Transmission returned HTTP 401. Check the RPC user name and password."));
            Assert.That(diagnostics.GetProperty("source").GetProperty("path").GetString(), Is.EqualTo("Downloads"));
            Assert.That(diagnostics.GetProperty("source").GetProperty("exists").GetBoolean(), Is.False);
        }

        [Test]
        public async Task GetJournal_LimitOutOfRange_Returns400_Test() {
            await Login(StowageFactory.AdminPassword);

            HttpResponseMessage response = await client.GetAsync("/api/journal?limit=0");
            HttpResponseMessage valid = await client.GetAsync("/api/journal?minLevel=Warning&limit=5");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.That(valid.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }

        [Test]
        public async Task GetJournal_SearchWithCodes_MatchesNestedCode_Test() {
            await Login(StowageFactory.AdminPassword);
            LocalizedText stopped = new LocalizedText(TextCodes.ApplyStopped)
                .With("error", new LocalizedText(TextCodes.DestinationBusy, ("path", "VIDEO/Movies/Dune.mkv")));
            await using(AsyncServiceScope scope = factory.Services.CreateAsyncScope()) {
                IJournalRepository journal = scope.ServiceProvider.GetRequiredService<IJournalRepository>();
                await journal.AddAsync(
                    new JournalEntry(Guid.NewGuid(), DateTimeOffset.UtcNow, JournalLevel.Error, null, "Dune.Part.Two", stopped),
                    CancellationToken.None);
                await journal.AddAsync(
                    new JournalEntry(Guid.NewGuid(), DateTimeOffset.UtcNow, JournalLevel.Info, null, "Severance", new LocalizedText(TextCodes.ApplyStarted)),
                    CancellationToken.None);
            }

            JsonElement entries = await GetJson("/api/journal?search=%D0%B7%D0%B0%D0%BD%D1%8F%D1%82&codes=destinationBusy&codes=crossDevice");

            Assert.That(entries.GetArrayLength(), Is.EqualTo(1));
            Assert.That(
                entries[0].GetProperty("message").GetRawText(),
                Is.EqualTo("""{"code":"applyStopped","args":{},"nested":{"error":{"code":"destinationBusy","args":{"path":"VIDEO/Movies/Dune.mkv"},"message":"Path is already taken: VIDEO/Movies/Dune.mkv"}},"message":"Placing stopped: Path is already taken: VIDEO/Movies/Dune.mkv"}"""));
        }

        [TestCase("/")]
        [TestCase("/placements/3f2a")]
        [TestCase("/settings")]
        public async Task Get_SpaRoute_ReturnsIndexWithoutLogin_Test(string path) {
            HttpResponseMessage response = await client.GetAsync(path);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("<html><body>stowage-ui</body></html>"));
        }

        [Test]
        public async Task Get_UnknownApiRoute_Returns404InsteadOfIndex_Test() {
            await Login(StowageFactory.AdminPassword);

            HttpResponseMessage response = await client.GetAsync("/api/nothing-here");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        }

        [Test]
        public async Task Get_AnyResponse_CarriesSecurityHeaders_Test() {
            HttpResponseMessage response = await client.GetAsync("/");

            Assert.That(response.Headers.GetValues("X-Content-Type-Options").Single(), Is.EqualTo("nosniff"));
            Assert.That(response.Headers.GetValues("X-Frame-Options").Single(), Is.EqualTo("DENY"));
            Assert.That(response.Headers.GetValues("Referrer-Policy").Single(), Is.EqualTo("no-referrer"));
            Assert.That(
                response.Headers.GetValues("Content-Security-Policy").Single(),
                Is.EqualTo("default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:"));
        }

        Task<HttpResponseMessage> Login(string password) {
            return client.PostAsJsonAsync("/api/auth/login", new { password });
        }

        async Task<JsonElement> GetJson(string path) {
            HttpResponseMessage response = await client.GetAsync(path);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            return await response.Content.ReadFromJsonAsync<JsonElement>();
        }

        async Task<StowageSettings> GetSettings() {
            return (await client.GetFromJsonAsync<StowageSettings>("/api/settings", StowageJson.Options))!;
        }

        async Task<Placement> SeedPlacement(string name, PlacementStatus status, string hash = "9f3c1d2e4b5a69788796a5b4c3d2e1f001122334") {
            await using AsyncServiceScope scope = factory.Services.CreateAsyncScope();
            Placement placement = PlacementFactory.Create(name, hash, 2, status);
            await scope.ServiceProvider.GetRequiredService<IPlacementRepository>().AddAsync(placement, CancellationToken.None);
            return placement;
        }
    }
}
