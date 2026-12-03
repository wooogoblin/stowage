using Stowage.Core.Texts;

namespace Stowage.Core.Classification {
    public record ClassificationResult(Guid? CategoryId, string? RuleName, LocalizedText Reason);
}
