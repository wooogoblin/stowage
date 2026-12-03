using Stowage.Core.Settings;

namespace Stowage.Service.Controllers.Models {
    public record ErrorResponse(IReadOnlyList<ValidationError> Errors);
}
