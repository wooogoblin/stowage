using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Stowage.Core.Facades;
using Stowage.Core.Facades.Models;
using Stowage.Service.Controllers.Models;

namespace Stowage.Service.Controllers {
    [ApiController]
    [Route("api/preview")]
    [Authorize]
    public class PreviewController(PreviewFacade facade) : ControllerBase {
        [HttpPost]
        public async Task<ActionResult<PreviewResultDto>> PreviewAsync(
            [FromBody] PreviewRequest request,
            CancellationToken cancellationToken) {
            return await facade.PreviewAsync(request, cancellationToken);
        }

        [HttpPost("rules")]
        public async Task<ActionResult<IReadOnlyList<RulePreviewDto>>> PreviewRulesAsync(
            [FromBody] RulesPreviewRequest request,
            CancellationToken cancellationToken) {
            return Ok(await facade.PreviewRulesAsync(request.Rules, cancellationToken));
        }
    }
}
