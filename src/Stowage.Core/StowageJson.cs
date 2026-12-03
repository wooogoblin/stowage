using System.Text.Json;
using System.Text.Json.Serialization;

namespace Stowage.Core {
    public static class StowageJson {
        public static readonly JsonSerializerOptions Options = Create();

        static JsonSerializerOptions Create() {
            JsonSerializerOptions options = new(JsonSerializerDefaults.Web);
            options.Converters.Add(new JsonStringEnumConverter());
            return options;
        }
    }
}
