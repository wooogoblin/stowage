namespace Stowage.Core.Planning {
    public static class LibraryPathValidator {
        public static string? Validate(string? relativePath) {
            if(string.IsNullOrEmpty(relativePath)) {
                return "Путь не указан.";
            }

            if(relativePath.Any(char.IsControl)) {
                return $"Путь «{relativePath}» содержит недопустимые символы.";
            }

            foreach(string segment in relativePath.Split('/')) {
                if(segment.Length == 0) {
                    return $"Путь «{relativePath}» содержит пустой элемент.";
                }

                if(segment is "." or "..") {
                    return $"Путь «{relativePath}» содержит элемент «{segment}».";
                }

                if(OperatingSystem.IsWindows()) {
                    if(segment.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) {
                        return $"Путь «{relativePath}» содержит недопустимые символы.";
                    }

                    if(segment[^1] is '.' or ' ') {
                        return $"Элемент «{segment}» пути «{relativePath}» оканчивается точкой или пробелом.";
                    }
                }
            }

            return null;
        }
    }
}
