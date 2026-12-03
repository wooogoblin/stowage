namespace Stowage.Core.Facades.Models {
    public record DiagnosticsDto(
        TransmissionDiagnosticsDto Transmission,
        SourceDiagnosticsDto Source,
        IReadOnlyList<CategoryDiagnosticsDto> Categories);
}
