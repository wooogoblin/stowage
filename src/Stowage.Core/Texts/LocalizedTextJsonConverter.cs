using System.Text.Json;
using System.Text.Json.Serialization;

namespace Stowage.Core.Texts {
    public class LocalizedTextJsonConverter : JsonConverter<LocalizedText> {
        public override LocalizedText Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) {
            if(reader.TokenType == JsonTokenType.String) {
                return LocalizedTextJson.Parse(reader.GetString()!);
            }

            if(reader.TokenType != JsonTokenType.StartObject) {
                throw new JsonException();
            }

            string? code = null;
            Dictionary<string, string>? args = null;
            Dictionary<string, LocalizedText>? nested = null;
            while(reader.Read() && reader.TokenType != JsonTokenType.EndObject) {
                string? property = reader.GetString();
                reader.Read();
                switch(property) {
                    case "code":
                        code = reader.TokenType == JsonTokenType.String ? reader.GetString() : throw new JsonException();
                        break;
                    case "args":
                        args = JsonSerializer.Deserialize<Dictionary<string, string>>(ref reader, options);
                        break;
                    case "nested":
                        nested = JsonSerializer.Deserialize<Dictionary<string, LocalizedText>>(ref reader, options);
                        break;
                    default:
                        reader.Skip();
                        break;
                }
            }

            if(code == null || args == null) {
                throw new JsonException();
            }

            return nested == null ? new LocalizedText(code, args) : new LocalizedText(code, args, nested);
        }

        public override void Write(Utf8JsonWriter writer, LocalizedText value, JsonSerializerOptions options) {
            writer.WriteStartObject();
            WriteBody(writer, value, options);
            writer.WriteEndObject();
        }

        public static void WriteBody(Utf8JsonWriter writer, LocalizedText value, JsonSerializerOptions options) {
            writer.WriteString("code", value.Code);
            writer.WriteStartObject("args");
            foreach(KeyValuePair<string, string> arg in value.Args) {
                writer.WriteString(arg.Key, arg.Value);
            }

            writer.WriteEndObject();
            if(value.Nested.Count == 0) {
                return;
            }

            writer.WriteStartObject("nested");
            foreach(KeyValuePair<string, LocalizedText> nested in value.Nested) {
                writer.WritePropertyName(nested.Key);
                JsonSerializer.Serialize(writer, nested.Value, options);
            }

            writer.WriteEndObject();
        }
    }
}
