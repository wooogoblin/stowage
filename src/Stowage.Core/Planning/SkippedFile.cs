namespace Stowage.Core.Planning {
    public record SkippedFile(string Path, SkipReason Reason, string? Detail);
}
