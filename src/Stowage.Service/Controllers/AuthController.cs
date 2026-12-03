using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Stowage.Service.Controllers.Models;
using Stowage.Service.Security;

namespace Stowage.Service.Controllers {
    [ApiController]
    [Route("api/auth")]
    [Authorize]
    public class AuthController(PasswordVerifier passwordVerifier) : ControllerBase {
        public const string LoginPolicy = "login";
        const string AdminName = "admin";

        [HttpPost("login")]
        [AllowAnonymous]
        [EnableRateLimiting(LoginPolicy)]
        public async Task<IActionResult> LoginAsync([FromBody] LoginRequest request) {
            if(!passwordVerifier.Verify(request.Password)) {
                return Unauthorized();
            }

            ClaimsPrincipal principal = new(new ClaimsIdentity(
                [new Claim(ClaimTypes.Name, AdminName)],
                CookieAuthenticationDefaults.AuthenticationScheme));
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties { IsPersistent = true });
            return NoContent();
        }

        [HttpPost("logout")]
        public async Task<IActionResult> LogoutAsync() {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return NoContent();
        }

        [HttpGet("me")]
        public IActionResult Me() {
            return NoContent();
        }
    }
}
