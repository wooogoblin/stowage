using Stowage.Core.Texts;

namespace Stowage.Core.Facades.Models {
    public record TransmissionStatusDto(bool Connected, LocalizedText? Error, string? Version);
}
