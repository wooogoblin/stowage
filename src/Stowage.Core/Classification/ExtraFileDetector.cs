using System.Collections.Frozen;
using System.Text.RegularExpressions;

namespace Stowage.Core.Classification {
    public static class ExtraFileDetector {
        static readonly FrozenSet<string> ExtraNames = new[] { "sample", "samples", "trailer", "trailers" }
            .ToFrozenSet(StringComparer.OrdinalIgnoreCase);

        static readonly FrozenSet<string> ExtraExtensions = new[] { "nfo", "txt", "sfv", "diz", "url", "jpg", "png" }
            .ToFrozenSet();

        static readonly Regex NameSeparators = new(@"[^\p{L}\p{N}]+", RegexOptions.CultureInvariant);

        public static bool IsExtra(string path) {
            string[] segments = path.Split('/');
            string fileName = segments[^1];
            if(ExtraExtensions.Contains(FileExtensions.Of(fileName))) {
                return true;
            }

            string? lastToken = NameSeparators.Split(Path.GetFileNameWithoutExtension(fileName))
                .LastOrDefault(token => token.Length > 0);
            if(lastToken != null && ExtraNames.Contains(lastToken)) {
                return true;
            }

            return segments[..^1].Any(ExtraNames.Contains);
        }
    }
}
