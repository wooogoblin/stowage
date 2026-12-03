using Stowage.Core.Settings;

namespace Stowage.Core.Planning {
    public record PlannedFile(string Source, string Destination, FileAction Action, long Length);
}
