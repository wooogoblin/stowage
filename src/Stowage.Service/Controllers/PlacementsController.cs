using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Stowage.Core.Facades;
using Stowage.Core.Facades.Models;
using Stowage.Service.Controllers.Models;

namespace Stowage.Service.Controllers {
    [ApiController]
    [Route("api/placements")]
    [Authorize]
    public class PlacementsController(PlacementFacade facade) : ControllerBase {
        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<PlacementSummaryDto>>> GetListAsync(
            CancellationToken cancellationToken) {
            return Ok(await facade.GetListAsync(cancellationToken));
        }

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<PlacementDetailDto>> GetDetailAsync(Guid id, CancellationToken cancellationToken) {
            PlacementDetailDto? detail = await facade.GetDetailAsync(id, cancellationToken);
            return detail == null ? NotFound() : Ok(detail);
        }

        [HttpPost("{id:guid}/commands")]
        public async Task<IActionResult> EnqueueCommandAsync(
            Guid id,
            [FromBody] PlacementCommandRequest request,
            CancellationToken cancellationToken) {
            bool found = await facade.EnqueueCommandAsync(id, request.Kind, request.CategoryId, cancellationToken, request.PlanVersion);
            return found ? Accepted() : NotFound();
        }

        [HttpPost("approve-all")]
        public async Task<IActionResult> ApproveAllAsync(
            [FromBody] Dictionary<Guid, Guid> planVersions,
            CancellationToken cancellationToken) {
            int count = await facade.EnqueueApproveAllAsync(planVersions, cancellationToken);
            return Accepted(new ApproveAllResponse(count));
        }
    }
}
