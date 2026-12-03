using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Stowage.Core.Facades;
using Stowage.Core.Facades.Models;

namespace Stowage.Service.Controllers {
    [ApiController]
    [Route("api/diagnostics")]
    [Authorize]
    public class DiagnosticsController(DiagnosticsFacade facade) : ControllerBase {
        [HttpGet]
        public async Task<ActionResult<DiagnosticsDto>> GetAsync(CancellationToken cancellationToken) {
            return await facade.GetAsync(cancellationToken);
        }
    }
}
