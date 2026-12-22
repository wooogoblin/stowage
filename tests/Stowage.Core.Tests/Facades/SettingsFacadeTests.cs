using System.Text.Json;
using System.Text.Json.Nodes;
using Stowage.Core.Facades;
using Stowage.Core.Processing;
using Stowage.Core.Settings;
using Stowage.Core.Tests.Fakes;
using Stowage.Core.Texts;
using Stowage.Core.Validation;

namespace Stowage.Core.Tests.Facades {
    [TestFixture]
    public class SettingsFacadeTests {
        InMemorySettingsRepository repository = null!;
        SettingsFacade facade = null!;
        ScanState scanState = null!;
        PlacementCommandQueue queue = null!;

        [SetUp]
        public void SetUp() {
            scanState = new ScanState { TransmissionVersion = "4.0.6" };
            queue = new PlacementCommandQueue();
            repository = new InMemorySettingsRepository(TestSettings.Create(ProcessingMode.DryRun));
            facade = new SettingsFacade(repository, scanState, queue);
        }

        static string Serialize(StowageSettings settings) {
            return JsonSerializer.Serialize(settings, StowageJson.Options);
        }

        static StowageSettings WithPassword(StowageSettings settings, string? password) {
            return settings with { Transmission = settings.Transmission with { Password = password } };
        }

        [Test]
        public async Task GetAsync_SavedPassword_ReturnsSettingsWithNullPassword_Test() {
            StowageSettings settings = await facade.GetAsync(CancellationToken.None);

            Assert.That(settings, Is.EqualTo(WithPassword(repository.Current, null)));
            Assert.That(repository.Current.Transmission.Password, Is.EqualTo("s3cret"));
        }

        [Test]
        public async Task GetAsync_NoPassword_ReturnsEmptyPassword_Test() {
            repository = new InMemorySettingsRepository(WithPassword(TestSettings.Create(ProcessingMode.DryRun), ""));
            facade = new SettingsFacade(repository, scanState, queue);

            StowageSettings settings = await facade.GetAsync(CancellationToken.None);

            Assert.That(
                settings.Transmission,
                Is.EqualTo(new TransmissionConnection("http://192.168.1.47:9091/transmission/rpc", "media", "")));
        }

        [Test]
        public async Task SaveAsync_NullPassword_KeepsSavedPasswordAndHidesIt_Test() {
            StowageSettings saved = await facade.SaveAsync(WithPassword(repository.Current, null), CancellationToken.None);

            Assert.That(saved.Transmission.Password, Is.Null);
            Assert.That(
                repository.Current.Transmission,
                Is.EqualTo(new TransmissionConnection("http://192.168.1.47:9091/transmission/rpc", "media", "s3cret")));
        }

        [TestCase("http://192.168.1.48:9091/transmission/rpc", "media", null)]
        [TestCase("http://192.168.1.47:9091/transmission/rpc", "admin", null)]
        [TestCase("http://192.168.1.47:9091/transmission/rpc", "media", "n3w-secret")]
        public async Task SaveAsync_ConnectionChanged_ForgetsConnectionStateAndRequestsScan_Test(string url, string user, string? password) {
            scanState.TransmissionConnected = true;
            scanState.TransmissionError = new LocalizedText(TextCodes.TransmissionUnavailable, ("error", "Connection refused"));
            Task wait = queue.WaitAsync(Timeout.InfiniteTimeSpan, CancellationToken.None);
            StowageSettings changed = repository.Current with { Transmission = new TransmissionConnection(url, user, password) };

            await facade.SaveAsync(changed, CancellationToken.None);

            await wait.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.That(scanState.TransmissionConnected, Is.False);
            Assert.That(scanState.TransmissionError, Is.Null);
            Assert.That(scanState.TransmissionVersion, Is.Null);
        }

        [Test]
        public async Task SaveAsync_ConnectionUnchanged_KeepsConnectionStateAndRequestsNoScan_Test() {
            LocalizedText error = new(TextCodes.TransmissionUnavailable, ("error", "Connection refused"));
            scanState.TransmissionConnected = true;
            scanState.TransmissionError = error;
            Task wait = queue.WaitAsync(Timeout.InfiniteTimeSpan, CancellationToken.None);
            StowageSettings changed = WithPassword(repository.Current, null) with { RetentionDays = 30 };

            await facade.SaveAsync(changed, CancellationToken.None);

            Assert.That(wait.IsCompleted, Is.False);
            Assert.That(scanState.TransmissionConnected, Is.True);
            Assert.That(scanState.TransmissionError, Is.EqualTo(error));
            Assert.That(scanState.TransmissionVersion, Is.EqualTo("4.0.6"));
        }

        [Test]
        public async Task SaveAsync_NewPassword_ReplacesSavedPasswordAndHidesIt_Test() {
            StowageSettings saved = await facade.SaveAsync(WithPassword(repository.Current, "n3w-secret"), CancellationToken.None);

            Assert.That(saved.Transmission.Password, Is.Null);
            Assert.That(repository.Current.Transmission.Password, Is.EqualTo("n3w-secret"));
        }

        [Test]
        public async Task SaveAsync_EmptyPassword_RemovesSavedPassword_Test() {
            StowageSettings saved = await facade.SaveAsync(WithPassword(repository.Current, ""), CancellationToken.None);

            Assert.That(saved.Transmission.Password, Is.EqualTo(""));
            Assert.That(repository.Current.Transmission.Password, Is.EqualTo(""));
        }

        [Test]
        public async Task SaveAsync_AddressWithoutSchemeAndPath_SavesAndReturnsNormalizedAddress_Test() {
            StowageSettings edited = repository.Current with {
                Transmission = new TransmissionConnection("192.168.1.47:9091", "media", null)
            };

            StowageSettings saved = await facade.SaveAsync(edited, CancellationToken.None);

            Assert.That(
                saved.Transmission,
                Is.EqualTo(new TransmissionConnection("http://192.168.1.47:9091/transmission/rpc", "media", null)));
            Assert.That(repository.Current.Transmission.Url, Is.EqualTo("http://192.168.1.47:9091/transmission/rpc"));
        }

        [Test]
        public async Task SaveAsync_ValidSettings_SavesAndBumpsRevision_Test() {
            StowageSettings edited = repository.Current with { Mode = ProcessingMode.Approval, PollIntervalSeconds = 120 };

            StowageSettings saved = await facade.SaveAsync(edited, CancellationToken.None);

            Assert.That(saved.Revision, Is.EqualTo(1));
            Assert.That(saved.Mode, Is.EqualTo(ProcessingMode.Approval));
            Assert.That(repository.Current.PollIntervalSeconds, Is.EqualTo(120));
        }

        [Test]
        public void SaveAsync_InvalidSettings_ThrowsValidationExceptionAndSavesNothing_Test() {
            StowageSettings edited = repository.Current with { PollIntervalSeconds = 5, RetentionDays = 0 };

            StowageValidationException? exception = Assert.ThrowsAsync<StowageValidationException>(
                () => facade.SaveAsync(edited, CancellationToken.None));

            Assert.That(
                exception!.Errors,
                Is.EqualTo(new[] {
                    new ValidationError("pollIntervalSeconds", new LocalizedText(TextCodes.PollIntervalRange)),
                    new ValidationError("retentionDays", new LocalizedText(TextCodes.RetentionRange))
                }));
            Assert.That(repository.Current.Revision, Is.EqualTo(0));
            Assert.That(repository.Current.PollIntervalSeconds, Is.EqualTo(60));
        }

        [Test]
        public async Task SaveAsync_StaleRevision_PropagatesConflict_Test() {
            await facade.SaveAsync(repository.Current, CancellationToken.None);
            StowageSettings stale = repository.Current with { Revision = 0 };

            Assert.ThrowsAsync<SettingsConflictException>(() => facade.SaveAsync(stale, CancellationToken.None));
        }

        [Test]
        public async Task ExportAsync_Settings_ProducesCamelCaseJsonWithStringEnumsAndNoRevision_Test() {
            await facade.SaveAsync(repository.Current, CancellationToken.None);

            string json = await facade.ExportAsync(CancellationToken.None);

            JsonObject document = JsonNode.Parse(json)!.AsObject();
            Assert.That(document.ContainsKey("revision"), Is.False);
            Assert.That(document["mode"]!.GetValue<string>(), Is.EqualTo("DryRun"));
            Assert.That(document["pollIntervalSeconds"]!.GetValue<int>(), Is.EqualTo(60));
            Assert.That(document["pathMapping"]!["librarySourceDir"]!.GetValue<string>(), Is.EqualTo("VIDEO/Downloads"));
            Assert.That(document["categories"]!.AsArray(), Has.Count.EqualTo(4));
            Assert.That(document["categories"]![2]!["nameMismatchPolicy"]!.GetValue<string>(), Is.EqualTo("PreserveStructure"));
            Assert.That(document["categories"]![2]!["keepSubfolders"]!.GetValue<bool>(), Is.True);
            Assert.That(document["categories"]![0]!["layout"]!.GetValue<string>(), Is.EqualTo("Template"));
        }

        [Test]
        public async Task ExportAsync_SavedPassword_WritesNullPassword_Test() {
            string json = await facade.ExportAsync(CancellationToken.None);

            JsonObject document = JsonNode.Parse(json)!.AsObject();
            Assert.That(
                document["transmission"]!.ToJsonString(),
                Is.EqualTo("{\"url\":\"http://192.168.1.47:9091/transmission/rpc\",\"user\":\"media\",\"password\":null}"));
        }

        [Test]
        public async Task ImportAsync_NullPassword_KeepsCurrentPassword_Test() {
            JsonObject document = JsonNode.Parse(Serialize(repository.Current))!.AsObject();
            document["transmission"] = JsonNode.Parse("{\"url\":\"http://nas.local:9091\",\"user\":\"media\",\"password\":null}");

            StowageSettings imported = await facade.ImportAsync(document.ToJsonString(), CancellationToken.None);

            Assert.That(
                imported.Transmission,
                Is.EqualTo(new TransmissionConnection("http://nas.local:9091/transmission/rpc", "media", null)));
            Assert.That(
                repository.Current.Transmission,
                Is.EqualTo(new TransmissionConnection("http://nas.local:9091/transmission/rpc", "media", "s3cret")));
        }

        [Test]
        public async Task ImportAsync_ExportedFile_RestoresSettingsOnCurrentRevision_Test() {
            StowageSettings original = repository.Current with { Mode = ProcessingMode.Approval, RetentionDays = 30 };
            await facade.SaveAsync(original, CancellationToken.None);
            string json = await facade.ExportAsync(CancellationToken.None);
            await facade.SaveAsync(repository.Current with { Mode = ProcessingMode.Automatic, RetentionDays = 365 }, CancellationToken.None);
            int revisionBefore = repository.Current.Revision;

            StowageSettings imported = await facade.ImportAsync(json, CancellationToken.None);

            Assert.That(imported.Revision, Is.EqualTo(revisionBefore + 1));
            Assert.That(Serialize(imported), Is.EqualTo(Serialize(WithPassword(original, null) with { Revision = revisionBefore + 1 })));
            Assert.That(Serialize(repository.Current), Is.EqualTo(Serialize(original with { Revision = revisionBefore + 1 })));
        }

        [Test]
        public async Task ImportAsync_FileWithForeignRevision_UsesCurrentRevision_Test() {
            JsonObject document = JsonNode.Parse(Serialize(repository.Current))!.AsObject();
            document["revision"] = 42;
            document["retentionDays"] = 45;

            StowageSettings imported = await facade.ImportAsync(document.ToJsonString(), CancellationToken.None);

            Assert.That(imported.Revision, Is.EqualTo(1));
            Assert.That(imported.RetentionDays, Is.EqualTo(45));
        }

        [Test]
        public void ImportAsync_NotJson_ThrowsValidationExceptionWithoutField_Test() {
            StowageValidationException? exception = Assert.ThrowsAsync<StowageValidationException>(
                () => facade.ImportAsync("these are not settings", CancellationToken.None));

            Assert.That(exception!.Errors, Has.Count.EqualTo(1));
            Assert.That(exception.Errors[0].Field, Is.EqualTo(""));
            Assert.That(exception.Errors[0].Text.Code, Is.EqualTo(TextCodes.NotSettingsFile));
            Assert.That(repository.Current.Revision, Is.EqualTo(0));
        }

        [Test]
        public void ImportAsync_JsonWithWrongShape_ThrowsValidationExceptionWithoutField_Test() {
            StowageValidationException? exception = Assert.ThrowsAsync<StowageValidationException>(
                () => facade.ImportAsync("{\"mode\": \"Sometimes\"}", CancellationToken.None));

            Assert.That(exception!.Errors, Has.Count.EqualTo(1));
            Assert.That(exception.Errors[0].Field, Is.EqualTo(""));
            Assert.That(exception.Errors[0].Text.Code, Is.EqualTo(TextCodes.NotSettingsFile));
        }

        [Test]
        public void ImportAsync_NullDocument_ThrowsValidationException_Test() {
            StowageValidationException? exception = Assert.ThrowsAsync<StowageValidationException>(
                () => facade.ImportAsync("null", CancellationToken.None));

            Assert.That(
                exception!.Errors,
                Is.EqualTo(new[] { new ValidationError("", new LocalizedText(TextCodes.SettingsFileEmpty)) }));
        }

        [Test]
        public void ImportAsync_ValidJsonWithInvalidValues_ThrowsFieldErrorsAndSavesNothing_Test() {
            JsonObject document = JsonNode.Parse(Serialize(repository.Current))!.AsObject();
            document["pollIntervalSeconds"] = 5;

            StowageValidationException? exception = Assert.ThrowsAsync<StowageValidationException>(
                () => facade.ImportAsync(document.ToJsonString(), CancellationToken.None));

            Assert.That(
                exception!.Errors,
                Is.EqualTo(new[] { new ValidationError("pollIntervalSeconds", new LocalizedText(TextCodes.PollIntervalRange)) }));
            Assert.That(repository.Current.Revision, Is.EqualTo(0));
        }

        [Test]
        public void ImportAsync_JsonWithMissingSections_ThrowsFieldErrors_Test() {
            StowageValidationException? exception = Assert.ThrowsAsync<StowageValidationException>(
                () => facade.ImportAsync("{\"mode\": \"Automatic\"}", CancellationToken.None));

            Assert.That(exception!.Errors.Select(e => e.Field), Does.Contain("categories"));
            Assert.That(exception.Errors.Select(e => e.Field), Does.Contain("rules"));
            Assert.That(exception.Errors.Select(e => e.Field), Does.Contain("pathMapping"));
        }
    }
}
