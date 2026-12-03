namespace Stowage.Core.Settings {
    public record StowageSettings(
        int Revision,
        TransmissionConnection Transmission,
        ProcessingMode Mode,
        PathMapping PathMapping,
        int PollIntervalSeconds,
        CleanupPolicy DefaultCleanup,
        int RetentionDays,
        IReadOnlyList<Category> Categories,
        IReadOnlyList<ClassificationRule> Rules);
}
