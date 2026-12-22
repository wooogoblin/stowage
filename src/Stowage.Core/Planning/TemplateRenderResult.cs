using Stowage.Core.Texts;

namespace Stowage.Core.Planning {
    public record TemplateRenderResult(string? Path, LocalizedText? Error) {
        public string? ShowFolder { get; init; }
    }
}
