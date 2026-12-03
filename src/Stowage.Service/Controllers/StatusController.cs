using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Stowage.Core.Facades;
using Stowage.Core.Facades.Models;
using Stowage.Core.Processing;

namespace Stowage.Service.Controllers {
    [ApiController]
    [Route("api")]
    [Authorize]
    public class StatusController(StatusFacade facade, PlacementCommandQueue queue) : ControllerBase {
        [HttpGet("status")]
        public async Task<ActionResult<StatusDto>> GetAsync(CancellationToken cancellationToken) {
            return await facade.GetAsync(cancellationToken);
        }

        [HttpPost("scan")]
        public IActionResult Scan() {
            queue.RequestScan();
            return Accepted();
        }
    }
}
