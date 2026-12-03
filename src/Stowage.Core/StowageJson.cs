using System.Text.Json;
using System.Text.Json.Serialization;
using Stowage.Core.Texts;

namespace Stowage.Core {
    public static class StowageJson {
        public static readonly JsonSerializerOptions Options = Create();

        public static void AddConverters(JsonSerializerOptions options, LocalizedTextJsonConverter textConverter) {
            options.Converters.Add(new JsonStringEnumConverter());
            options.Converters.Add(textConverter);
        }

        static JsonSerializerOptions Create() {
            JsonSerializerOptions options = new(JsonSerializerDefaults.Web);
            AddConverters(options, new LocalizedTextJsonConverter());
            return options;
        }
    }
}
