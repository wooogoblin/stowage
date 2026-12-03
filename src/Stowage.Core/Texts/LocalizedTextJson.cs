using System.Text.Json;

namespace Stowage.Core.Texts {
    public static class LocalizedTextJson {
        public static string Serialize(LocalizedText text) {
            return JsonSerializer.Serialize(text, StowageJson.Options);
        }

        public static LocalizedText Parse(string value) {
            return TryParse(value) ?? new LocalizedText(TextCodes.Text, ("text", value));
        }

        public static LocalizedText? TryParse(string value) {
            if(!value.StartsWith('{')) {
                return null;
            }

            try {
                return JsonSerializer.Deserialize<LocalizedText>(value, StowageJson.Options);
            } catch(JsonException) {
                return null;
            }
        }
    }
}
