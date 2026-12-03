namespace Stowage.Core.Facades.Models {
    public record RulePreviewDto(
        string TorrentName,
        Guid? SavedCategoryId,
        string? SavedRuleName,
        Guid? DraftCategoryId,
        string? DraftRuleName);
}
