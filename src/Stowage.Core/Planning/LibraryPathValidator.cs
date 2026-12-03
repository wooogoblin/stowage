using Stowage.Core.Texts;

namespace Stowage.Core.Planning {
    public static class LibraryPathValidator {
        public static LocalizedText? Validate(string? relativePath) {
            if(string.IsNullOrEmpty(relativePath)) {
                return new LocalizedText(TextCodes.PathNotSet);
            }

            if(relativePath.Any(char.IsControl)) {
                return new LocalizedText(TextCodes.PathInvalidChars, ("path", relativePath));
            }

            foreach(string segment in relativePath.Split('/')) {
                if(segment.Length == 0) {
                    return new LocalizedText(TextCodes.PathEmptySegment, ("path", relativePath));
                }

                if(segment is "." or "..") {
                    return new LocalizedText(TextCodes.PathDotSegment, ("path", relativePath), ("segment", segment));
                }

                if(OperatingSystem.IsWindows()) {
                    if(segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) {
                        return new LocalizedText(TextCodes.PathInvalidChars, ("path", relativePath));
                    }

                    if(segment[^1] is '.' or ' ') {
                        return new LocalizedText(TextCodes.PathSegmentTrailingDot, ("segment", segment), ("path", relativePath));
                    }
                }
            }

            return null;
        }
    }
}
