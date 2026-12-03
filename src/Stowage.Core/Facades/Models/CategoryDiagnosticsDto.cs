using Stowage.Core.Texts;

namespace Stowage.Core.Facades.Models {
    public record CategoryDiagnosticsDto(
        Guid CategoryId,
        string Destination,
        bool Exists,
        bool Writable,
        bool HardlinkSupported,
        LocalizedText? Message);
}
