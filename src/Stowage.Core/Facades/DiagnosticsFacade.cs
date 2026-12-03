using Stowage.Core.Execution;
using Stowage.Core.Facades.Models;
using Stowage.Core.Settings;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;
using Stowage.Core.Validation;

namespace Stowage.Core.Facades {
    public class DiagnosticsFacade(
        ISettingsRepository settingsRepository,
        ITransmissionClient transmissionClient,
        ILibraryFileSystem fileSystem) {
        public async Task<DiagnosticsDto> GetAsync(CancellationToken cancellationToken) {
            StowageSettings settings = await settingsRepository.GetAsync(cancellationToken);
            TransmissionDiagnosticsDto transmission = await CheckTransmissionAsync(settings.Transmission, cancellationToken);

            string sourceDirectory = settings.PathMapping.LibrarySourceDir;
            SourceDiagnosticsDto source = new(
                sourceDirectory,
                fileSystem.DirectoryExists(sourceDirectory));
            List<CategoryDiagnosticsDto> categories = [];
            foreach(Category category in settings.Categories.Where(c => c.Destination.Length > 0)) {
                LibraryProbeResult probe = fileSystem.Probe(sourceDirectory, category.Destination);
                categories.Add(new CategoryDiagnosticsDto(
                    category.Id,
                    category.Destination,
                    probe.DestinationExists,
                    probe.Writable,
                    probe.HardlinkSupported,
                    probe.Message));
            }

            return new DiagnosticsDto(transmission, source, categories);
        }

        public async Task<TransmissionDiagnosticsDto> TestTransmissionAsync(
            TransmissionConnection draft,
            CancellationToken cancellationToken) {
            StowageSettings settings = await settingsRepository.GetAsync(cancellationToken);
            TransmissionConnection connection = draft.Resolve(settings.Transmission.Password);
            IReadOnlyList<ValidationError> errors = StowageSettingsValidator.ValidateTransmission(connection);
            if(errors.Count > 0) {
                throw new StowageValidationException(errors);
            }

            return await CheckTransmissionAsync(connection, cancellationToken);
        }

        async Task<TransmissionDiagnosticsDto> CheckTransmissionAsync(
            TransmissionConnection connection,
            CancellationToken cancellationToken) {
            try {
                string version = await transmissionClient.GetVersionAsync(connection, cancellationToken);
                return new TransmissionDiagnosticsDto(true, new LocalizedText(TextCodes.TransmissionVersion, ("version", version)));
            } catch(TransmissionException ex) {
                return new TransmissionDiagnosticsDto(false, ex.Text);
            }
        }
    }
}
