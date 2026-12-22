using System.Text.Json;
using System.Text.Json.Nodes;
using Stowage.Core.Processing;
using Stowage.Core.Settings;
using Stowage.Core.Texts;
using Stowage.Core.Validation;

namespace Stowage.Core.Facades {
    public class SettingsFacade(
        ISettingsRepository settingsRepository,
        ScanState scanState,
        PlacementCommandQueue commandQueue) {
        const string RevisionProperty = "revision";

        static readonly JsonSerializerOptions ExportOptions = new(StowageJson.Options) { WriteIndented = true };

        public async Task<StowageSettings> GetAsync(CancellationToken cancellationToken) {
            return HidePassword(await settingsRepository.GetAsync(cancellationToken));
        }

        public async Task<StowageSettings> SaveAsync(StowageSettings settings, CancellationToken cancellationToken) {
            StowageSettings current = await settingsRepository.GetAsync(cancellationToken);
            StowageSettings resolved = settings.Transmission == null
                ? settings
                : settings with { Transmission = settings.Transmission.Resolve(current.Transmission.Password) };
            IReadOnlyList<ValidationError> errors = StowageSettingsValidator.Validate(resolved);
            if(errors.Count > 0) {
                throw new StowageValidationException(errors);
            }

            StowageSettings saved = await settingsRepository.SaveAsync(resolved, cancellationToken);
            if(saved.Transmission != current.Transmission) {
                scanState.TransmissionConnected = false;
                scanState.TransmissionError = null;
                scanState.TransmissionVersion = null;
                commandQueue.RequestScan();
            }

            return HidePassword(saved);
        }

        public async Task<string> ExportAsync(CancellationToken cancellationToken) {
            StowageSettings settings = await settingsRepository.GetAsync(cancellationToken);
            StowageSettings exported = settings with { Transmission = settings.Transmission with { Password = null } };
            JsonObject document = JsonSerializer.SerializeToNode(exported, StowageJson.Options)!.AsObject();
            document.Remove(RevisionProperty);
            return document.ToJsonString(ExportOptions);
        }

        public async Task<StowageSettings> ImportAsync(string json, CancellationToken cancellationToken) {
            StowageSettings? imported;
            try {
                imported = JsonSerializer.Deserialize<StowageSettings>(json, StowageJson.Options);
            } catch(JsonException ex) {
                throw new StowageValidationException([new ValidationError("", new LocalizedText(TextCodes.NotSettingsFile, ("error", ex.Message)))]);
            }

            if(imported == null) {
                throw new StowageValidationException([new ValidationError("", new LocalizedText(TextCodes.SettingsFileEmpty))]);
            }

            StowageSettings current = await settingsRepository.GetAsync(cancellationToken);
            return await SaveAsync(imported with { Revision = current.Revision }, cancellationToken);
        }

        static StowageSettings HidePassword(StowageSettings settings) {
            string? password = string.IsNullOrEmpty(settings.Transmission.Password) ? "" : null;
            return settings with { Transmission = settings.Transmission with { Password = password } };
        }
    }
}
