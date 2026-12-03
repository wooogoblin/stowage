namespace Stowage.Service.Controllers.Models {
    public record ErrorResponse(IReadOnlyList<ValidationErrorResponse> Errors);
}
