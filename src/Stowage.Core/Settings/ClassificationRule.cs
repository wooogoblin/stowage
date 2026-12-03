namespace Stowage.Core.Settings {
    public record ClassificationRule(
        Guid Id,
        string Name,
        bool Enabled,
        Guid CategoryId,
        IReadOnlyList<string> Labels,
        string TrackerDomain,
        string NamePattern,
        IReadOnlyList<string> Extensions,
        int MinExtensionSharePercent,
        int? MaxMatchingFiles);
}
