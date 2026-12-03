namespace Stowage.Core.Facades.Models {
    public record TransmissionStatusDto(bool Connected, string? Error, string? Version);
}
