using Moq;
using Stowage.Core.Execution;
using Stowage.Core.Facades;
using Stowage.Core.Facades.Models;
using Stowage.Core.Settings;
using Stowage.Core.Tests.Fakes;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;
using Stowage.Core.Validation;

namespace Stowage.Core.Tests.Facades {
    [TestFixture]
    public class DiagnosticsFacadeTests {
        StowageSettings settings = null!;
        Mock<ITransmissionClient> transmission = null!;
        InMemoryLibraryFileSystem fileSystem = null!;
        DiagnosticsFacade facade = null!;

        [SetUp]
        public void SetUp() {
            settings = TestSettings.Create(ProcessingMode.DryRun);
            settings = TestSettings.WithCategory(settings, "Books", c => c with { Destination = "" });
            transmission = new Mock<ITransmissionClient>();
            fileSystem = new InMemoryLibraryFileSystem();
            facade = new DiagnosticsFacade(new InMemorySettingsRepository(settings), transmission.Object, fileSystem);
        }

        [Test]
        public async Task GetAsync_TransmissionUnavailable_ReportsNotOkWithMessage_Test() {
            transmission
                .Setup(t => t.GetVersionAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TransmissionException(new LocalizedText(TextCodes.TransmissionUnavailable, ("error", "Connection refused")), null));

            DiagnosticsDto diagnostics = await facade.GetAsync(CancellationToken.None);

            Assert.That(
                diagnostics.Transmission,
                Is.EqualTo(new TransmissionDiagnosticsDto(false, new LocalizedText(TextCodes.TransmissionUnavailable, ("error", "Connection refused")))));
        }

        [Test]
        public async Task GetAsync_TransmissionAvailable_ReportsVersion_Test() {
            transmission
                .Setup(t => t.GetVersionAsync(It.Is<TransmissionConnection>(c => c == settings.Transmission), It.IsAny<CancellationToken>()))
                .ReturnsAsync("4.0.6");

            DiagnosticsDto diagnostics = await facade.GetAsync(CancellationToken.None);

            Assert.That(diagnostics.Transmission, Is.EqualTo(new TransmissionDiagnosticsDto(true, new LocalizedText(TextCodes.TransmissionVersion, ("version", "4.0.6")))));
        }

        [Test]
        public async Task GetAsync_Categories_ProbesEveryCategoryWithDestination_Test() {
            transmission.Setup(t => t.GetVersionAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>())).ReturnsAsync("4.0.6");
            fileSystem.AddDirectory("VIDEO/Downloads");
            fileSystem.ProbeResult = new LibraryProbeResult(true, true, true, false, new LocalizedText(TextCodes.CrossDevice));

            DiagnosticsDto diagnostics = await facade.GetAsync(CancellationToken.None);

            Assert.That(diagnostics.Source, Is.EqualTo(new SourceDiagnosticsDto("VIDEO/Downloads", true)));
            Assert.That(
                diagnostics.Categories.Select(c => c.Destination),
                Is.EqualTo(new[] { "VIDEO/Series", "VIDEO/Movies", "MUSIC" }));
            Assert.That(
                diagnostics.Categories[0],
                Is.EqualTo(new CategoryDiagnosticsDto(
                    TestSettings.Category(settings, "TV Shows").Id,
                    "VIDEO/Series",
                    true,
                    true,
                    false,
                    new LocalizedText(TextCodes.CrossDevice))));
            Assert.That(
                fileSystem.Probes.Select(p => p.Destination),
                Is.EqualTo(new[] { "VIDEO/Series", "VIDEO/Movies", "MUSIC" }));
            Assert.That(fileSystem.Probes.Select(p => p.Source), Is.All.EqualTo("VIDEO/Downloads"));
        }

        [Test]
        public async Task GetAsync_SourceMissing_ReportsItAndCategoryProblems_Test() {
            transmission.Setup(t => t.GetVersionAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>())).ReturnsAsync("4.0.6");
            fileSystem.ProbeResult = new LibraryProbeResult(false, false, false, false, new LocalizedText(TextCodes.DownloadDirNotFound, ("path", "VIDEO/Downloads")));

            DiagnosticsDto diagnostics = await facade.GetAsync(CancellationToken.None);

            Assert.That(diagnostics.Source, Is.EqualTo(new SourceDiagnosticsDto("VIDEO/Downloads", false)));
            Assert.That(
                diagnostics.Categories[1],
                Is.EqualTo(new CategoryDiagnosticsDto(
                    TestSettings.Category(settings, "Movies").Id,
                    "VIDEO/Movies",
                    false,
                    false,
                    false,
                    new LocalizedText(TextCodes.DownloadDirNotFound, ("path", "VIDEO/Downloads")))));
        }

        [Test]
        public async Task TestTransmissionAsync_Reachable_ReportsVersionForNormalizedDraft_Test() {
            TransmissionConnection expected = new("http://192.168.1.50:9091/transmission/rpc", "media", "n3w-secret");
            transmission
                .Setup(t => t.GetVersionAsync(It.Is<TransmissionConnection>(c => c == expected), It.IsAny<CancellationToken>()))
                .ReturnsAsync("4.1.4");

            TransmissionDiagnosticsDto result = await facade.TestTransmissionAsync(
                new TransmissionConnection(" 192.168.1.50:9091 ", "media", "n3w-secret"),
                CancellationToken.None);

            Assert.That(result, Is.EqualTo(new TransmissionDiagnosticsDto(true, new LocalizedText(TextCodes.TransmissionVersion, ("version", "4.1.4")))));
        }

        [Test]
        public async Task TestTransmissionAsync_TransmissionFails_ReportsNotOkWithMessage_Test() {
            transmission
                .Setup(t => t.GetVersionAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TransmissionException(new LocalizedText(TextCodes.TransmissionUnauthorized), null));

            TransmissionDiagnosticsDto result = await facade.TestTransmissionAsync(
                new TransmissionConnection("http://192.168.1.47:9091/transmission/rpc", "media", "wrong"),
                CancellationToken.None);

            Assert.That(
                result,
                Is.EqualTo(new TransmissionDiagnosticsDto(false, new LocalizedText(TextCodes.TransmissionUnauthorized))));
        }

        [Test]
        public async Task TestTransmissionAsync_NullPassword_UsesSavedPassword_Test() {
            transmission
                .Setup(t => t.GetVersionAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync("4.1.4");

            await facade.TestTransmissionAsync(
                new TransmissionConnection("http://nas.local:9091/", "media", null),
                CancellationToken.None);

            transmission.Verify(
                t => t.GetVersionAsync(
                    new TransmissionConnection("http://nas.local:9091/transmission/rpc", "media", "s3cret"),
                    It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Test]
        public void TestTransmissionAsync_InvalidUrl_ThrowsValidationErrorWithoutRequest_Test() {
            StowageValidationException? exception = Assert.ThrowsAsync<StowageValidationException>(
                () => facade.TestTransmissionAsync(
                    new TransmissionConnection("ftp://nas.local/transmission/rpc", "media", null),
                    CancellationToken.None));

            Assert.That(
                exception!.Errors,
                Is.EqualTo(new[] {
                    new ValidationError(
                        "transmission.url",
                        new LocalizedText(TextCodes.TransmissionUrlInvalid))
                }));
            transmission.Verify(
                t => t.GetVersionAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }
    }
}
