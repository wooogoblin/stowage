using Stowage.Core.Settings;

namespace Stowage.Core.Validation {
    public class StowageValidationException(IReadOnlyList<ValidationError> errors)
        : Exception(string.Join(" ", errors.Select(e => e.Message))) {
        public IReadOnlyList<ValidationError> Errors { get; } = errors;
    }
}
