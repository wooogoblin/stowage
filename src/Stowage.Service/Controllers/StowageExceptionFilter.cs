using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Stowage.Core.Settings;
using Stowage.Core.Torrents;
using Stowage.Core.Validation;
using Stowage.Service.Controllers.Models;

namespace Stowage.Service.Controllers {
    public class StowageExceptionFilter : IExceptionFilter {
        public void OnException(ExceptionContext context) {
            switch(context.Exception) {
                case StowageValidationException validation:
                    context.Result = new ObjectResult(new ErrorResponse(validation.Errors.Select(ValidationErrorResponse.From).ToList())) {
                        StatusCode = StatusCodes.Status400BadRequest
                    };
                    break;
                case SettingsConflictException:
                    context.Result = new ObjectResult(SettingsConflictException.ConflictText) {
                        StatusCode = StatusCodes.Status409Conflict
                    };
                    break;
                case TransmissionException transmission:
                    context.Result = new ObjectResult(
                        new ErrorResponse([ValidationErrorResponse.From(new ValidationError("", transmission.Text))])) {
                        StatusCode = StatusCodes.Status502BadGateway
                    };
                    break;
                default:
                    return;
            }

            context.ExceptionHandled = true;
        }
    }
}
