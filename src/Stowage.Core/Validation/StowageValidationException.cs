using Stowage.Core.Settings;
using Stowage.Core.Texts;

namespace Stowage.Core.Validation {
    public class StowageValidationException(IReadOnlyList<ValidationError> errors)
        : Exception(string.Join(" ", errors.Select(e => EnglishTexts.Format(e.Text)))) {
        public IReadOnlyList<ValidationError> Errors { get; } = errors;
    }
}
