using System.Text.Json.Serialization;
using Stowage.Core.Settings;
using Stowage.Core.Texts;

namespace Stowage.Service.Controllers.Models {
    public record ValidationErrorResponse(
        string Field,
        string Code,
        IReadOnlyDictionary<string, string> Args,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyDictionary<string, LocalizedText>? Nested,
        string Message) {
        public static ValidationErrorResponse From(ValidationError error) {
            return new ValidationErrorResponse(
                error.Field,
                error.Text.Code,
                error.Text.Args,
                error.Text.Nested.Count == 0 ? null : error.Text.Nested,
                EnglishTexts.Format(error.Text));
        }
    }
}
