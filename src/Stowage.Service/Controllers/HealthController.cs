using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Stowage.Service.Controllers.Models;

namespace Stowage.Service.Controllers {
    [ApiController]
    [Route("api/health")]
    [AllowAnonymous]
    public class HealthController : ControllerBase {
        [HttpGet]
        public HealthResponse Get() {
            return new HealthResponse("healthy", AppVersion.Current);
        }
    }
}
