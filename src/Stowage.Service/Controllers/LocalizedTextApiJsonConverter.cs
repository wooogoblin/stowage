using System.Text.Json;
using Stowage.Core.Texts;

namespace Stowage.Service.Controllers {
    public class LocalizedTextApiJsonConverter : LocalizedTextJsonConverter {
        public override void Write(Utf8JsonWriter writer, LocalizedText value, JsonSerializerOptions options) {
            writer.WriteStartObject();
            WriteBody(writer, value, options);
            writer.WriteString("message", EnglishTexts.Format(value));
            writer.WriteEndObject();
        }
    }
}
