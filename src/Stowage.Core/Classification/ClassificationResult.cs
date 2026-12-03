namespace Stowage.Core.Classification {
    public record ClassificationResult(Guid? CategoryId, string? RuleName, string Reason);
}
