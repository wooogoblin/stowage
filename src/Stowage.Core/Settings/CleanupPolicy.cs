namespace Stowage.Core.Settings {
    public record CleanupPolicy(CleanupKind Kind, double? SeedDays, double? Ratio);
}
