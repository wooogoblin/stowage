using Stowage.Core.Settings;

namespace Stowage.Core.Planning {
    public static class PathMapper {
        public static string? ToLibrarySource(PathMapping mapping, string downloadDir) {
            string? transmissionDir = NormalizeDownloadDirectory(mapping.TransmissionDownloadDir);
            string? directory = NormalizeDownloadDirectory(downloadDir);
            if(transmissionDir == null || directory == null || !IsWithin(directory, transmissionDir)) {
                return null;
            }

            return mapping.LibrarySourceDir.TrimEnd('/') + directory[transmissionDir.Length..];
        }

        internal static string? NormalizeDownloadDirectory(string path) {
            if(!path.StartsWith('/')) {
                return null;
            }

            string[] segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if(segments.Contains("..")) {
                return null;
            }

            return string.Concat(segments.Where(segment => segment != ".").Select(segment => "/" + segment));
        }

        public static bool IsWithin(string path, string root) {
            string trimmedRoot = root.TrimEnd('/');
            return path == trimmedRoot || path.StartsWith(trimmedRoot + "/", StringComparison.Ordinal);
        }
    }
}
