using Stowage.Core.Settings;

namespace Stowage.Core.Planning {
    public static class PathMapper {
        public static string? ToLibrarySource(PathMapping mapping, string downloadDir) {
            string transmissionDir = mapping.TransmissionDownloadDir.TrimEnd('/');
            string directory = downloadDir.TrimEnd('/');
            if(!IsWithin(directory, transmissionDir)) {
                return null;
            }

            return mapping.LibrarySourceDir.TrimEnd('/') + directory[transmissionDir.Length..];
        }

        public static bool IsWithin(string path, string root) {
            string trimmedRoot = root.TrimEnd('/');
            return path == trimmedRoot || path.StartsWith(trimmedRoot + "/", StringComparison.Ordinal);
        }
    }
}
