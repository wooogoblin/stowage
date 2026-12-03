using Stowage.Core.Texts;

namespace Stowage.Core.Execution {
    public record LibraryProbeResult(
        bool SourceExists,
        bool DestinationExists,
        bool Writable,
        bool HardlinkSupported,
        LocalizedText? Message);
}
