using System.Text.Json;
using Stowage.Core;
using Stowage.Core.Texts;
using Stowage.Service.Controllers;

namespace Stowage.Service.Tests.Api {
    [TestFixture]
    public class LocalizedTextApiJsonConverterTests {
        static readonly JsonSerializerOptions ApiOptions = CreateApiOptions();

        static readonly LocalizedText ActionUnavailable = new LocalizedText(TextCodes.ActionUnavailable)
            .With("action", new LocalizedText(TextCodes.CommandRollback))
            .With("status", new LocalizedText(TextCodes.StatusDone));

        [Test]
        public void Serialize_NestedText_WritesMessageAtEveryLevel_Test() {
            Assert.That(
                JsonSerializer.Serialize(ActionUnavailable, ApiOptions),
                Is.EqualTo(
                    "{\"code\":\"actionUnavailable\",\"args\":{},\"nested\":{"
                    + "\"action\":{\"code\":\"commandRollback\",\"args\":{},\"message\":\"Roll back\"},"
                    + "\"status\":{\"code\":\"statusDone\",\"args\":{},\"message\":\"Placed\"}},"
                    + "\"message\":\"Action \\u0022Roll back\\u0022 is not available for a torrent in status \\u0022Placed\\u0022\"}"));
        }

        [Test]
        public void Deserialize_SerializedText_ReturnsSameText_Test() {
            string json = JsonSerializer.Serialize(ActionUnavailable, ApiOptions);

            Assert.That(JsonSerializer.Deserialize<LocalizedText>(json, ApiOptions), Is.EqualTo(ActionUnavailable));
        }

        static JsonSerializerOptions CreateApiOptions() {
            JsonSerializerOptions options = new(JsonSerializerDefaults.Web);
            StowageJson.AddConverters(options, new LocalizedTextApiJsonConverter());
            return options;
        }
    }
}
