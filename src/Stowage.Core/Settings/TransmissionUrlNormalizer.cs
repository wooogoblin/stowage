namespace Stowage.Core.Settings {
    public static class TransmissionUrlNormalizer {
        const string SchemeSeparator = "://";
        const string DefaultScheme = "http://";
        const string DefaultPath = "/transmission/rpc";

        public static string Normalize(string url) {
            string trimmed = url.Trim();
            if(trimmed.Length == 0) {
                return "";
            }

            string absolute = trimmed.Contains(SchemeSeparator, StringComparison.Ordinal) ? trimmed : DefaultScheme + trimmed;
            int authorityStart = absolute.IndexOf(SchemeSeparator, StringComparison.Ordinal) + SchemeSeparator.Length;
            int pathStart = absolute.IndexOfAny(['/', '?', '#'], authorityStart);
            if(pathStart < 0) {
                return absolute + DefaultPath;
            }

            int pathEnd = absolute.IndexOfAny(['?', '#'], pathStart);
            int pathLength = (pathEnd < 0 ? absolute.Length : pathEnd) - pathStart;
            if(pathLength > 1) {
                return absolute;
            }

            return absolute[..pathStart] + DefaultPath + absolute[(pathStart + pathLength)..];
        }
    }
}
