using Stowage.Core.Texts;

namespace Stowage.Core.Settings {
    public record ValidationError(string Field, LocalizedText Text);
}
