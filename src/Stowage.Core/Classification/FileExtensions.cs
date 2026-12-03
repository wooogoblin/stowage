namespace Stowage.Core.Classification {
    public static class FileExtensions {
        public static readonly IReadOnlyList<string> Video =
            ["mkv", "mp4", "avi", "mov", "m4v", "webm", "m2ts", "ts", "mpg", "mpeg", "wmv"];

        public static readonly IReadOnlyList<string> Audio =
            ["flac", "mp3", "m4a", "aac", "wav", "ogg", "opus", "ape", "alac", "wma"];

        public static readonly IReadOnlyList<string> Books = ["epub", "fb2", "mobi", "azw3", "djvu", "pdf"];

        public static string Of(string path) {
            return Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
        }
    }
}
