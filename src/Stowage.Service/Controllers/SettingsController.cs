using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Stowage.Core.Facades;
using Stowage.Core.Facades.Models;
using Stowage.Core.Settings;

namespace Stowage.Service.Controllers {
    [ApiController]
    [Route("api/settings")]
    [Authorize]
    public class SettingsController(SettingsFacade facade, DiagnosticsFacade diagnosticsFacade) : ControllerBase {
        const string ExportFileName = "stowage-settings.json";

        [HttpGet]
        public async Task<ActionResult<StowageSettings>> GetAsync(CancellationToken cancellationToken) {
            return await facade.GetAsync(cancellationToken);
        }

        [HttpPut]
        public async Task<ActionResult<StowageSettings>> SaveAsync(
            [FromBody] StowageSettings settings,
            CancellationToken cancellationToken) {
            return await facade.SaveAsync(settings, cancellationToken);
        }

        [HttpGet("export")]
        public async Task<IActionResult> ExportAsync(CancellationToken cancellationToken) {
            string json = await facade.ExportAsync(cancellationToken);
            return File(Encoding.UTF8.GetBytes(json), "application/json", ExportFileName);
        }

        [HttpPost("import")]
        public async Task<ActionResult<StowageSettings>> ImportAsync(
            [FromBody] JsonElement document,
            CancellationToken cancellationToken) {
            return await facade.ImportAsync(document.GetRawText(), cancellationToken);
        }

        [HttpPost("transmission/test")]
        public async Task<ActionResult<TransmissionDiagnosticsDto>> TestTransmissionAsync(
            [FromBody] TransmissionConnection connection,
            CancellationToken cancellationToken) {
            return await diagnosticsFacade.TestTransmissionAsync(connection, cancellationToken);
        }
    }
}
