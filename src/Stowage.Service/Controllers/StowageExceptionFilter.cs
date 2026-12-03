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
                    context.Result = new ObjectResult(new ErrorResponse(validation.Errors)) {
                        StatusCode = StatusCodes.Status400BadRequest
                    };
                    break;
                case SettingsConflictException conflict:
                    context.Result = new ObjectResult(new ConflictResponse(conflict.Message)) {
                        StatusCode = StatusCodes.Status409Conflict
                    };
                    break;
                case TransmissionException transmission:
                    context.Result = new ObjectResult(
                        new ErrorResponse([new ValidationError("", transmission.Message)])) {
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
