using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Stowage.Core.Facades;
using Stowage.Core.Journal;

namespace Stowage.Service.Controllers {
    [ApiController]
    [Route("api/journal")]
    [Authorize]
    public class JournalController(JournalFacade facade) : ControllerBase {
        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<JournalEntry>>> GetAsync(
            Guid? placementId,
            JournalLevel? minLevel,
            string? search,
            [FromQuery] string[]? codes,
            CancellationToken cancellationToken,
            [Range(1, 1000)] int limit = 200) {
            return Ok(await facade.GetAsync(new JournalFilter(placementId, minLevel, search, limit, codes), cancellationToken));
        }
    }
}
