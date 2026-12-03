using Stowage.Core.Placements;

namespace Stowage.Core.Execution {
    public interface ILibraryFileSystem {
        FileFingerprint? GetFingerprint(string path);
        bool FileExists(string path);
        bool DirectoryExists(string path);
        void CreateDirectory(string path);
        void CreateHardLink(string source, string destination);
        Task CopyAsync(string source, string destination, CancellationToken cancellationToken);
        void MoveNoReplace(string source, string destination);
        void DeleteFile(string path);
        void DeleteEmptyDirectories(string directory, string stopAt);
        void FlushDirectory(string directory);
        LibraryProbeResult Probe(string sourceDirectory, string destinationDirectory);
    }
}
