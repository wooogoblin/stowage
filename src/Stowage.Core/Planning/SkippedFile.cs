using Stowage.Core.Texts;

namespace Stowage.Core.Planning {
    public record SkippedFile(string Path, SkipReason Reason, LocalizedText? Detail);
}
