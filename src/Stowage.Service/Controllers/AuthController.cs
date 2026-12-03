using System.Net;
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
    public class AuthController(PasswordVerifier passwordVerifier, ILogger<AuthController> logger) : ControllerBase {
        public const string LoginPolicy = "login";
        const string AdminName = "admin";

        [HttpPost("login")]
        [AllowAnonymous]
        [EnableRateLimiting(LoginPolicy)]
        public async Task<IActionResult> LoginAsync([FromBody] LoginRequest request) {
            if(!passwordVerifier.Verify(request.Password)) {
                logger.LogWarning("Failed login from {ClientIp}", ClientIp());
                return Unauthorized();
            }

            ClaimsPrincipal principal = new(new ClaimsIdentity(
                [new Claim(ClaimTypes.Name, AdminName)],
                CookieAuthenticationDefaults.AuthenticationScheme));
            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties { IsPersistent = true });
            logger.LogInformation("Successful login from {ClientIp}", ClientIp());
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

        string ClientIp() {
            IPAddress? address = HttpContext.Connection.RemoteIpAddress;
            if(address is null) {
                return "unknown";
            }

            return (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString();
        }
    }
}
