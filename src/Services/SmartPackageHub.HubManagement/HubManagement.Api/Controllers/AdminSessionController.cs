using HubManagement.Application.Auth.DTOs;
using HubManagement.Application.Auth.Services;
using Microsoft.AspNetCore.Mvc;
using SmartPackageHub.Common.ConfigOptions;

namespace SmartPackageHub.HubManagement.Api.Controllers
{
    [ApiController]
    [Route("api/v{version:apiVersion}/auth")]
    public sealed class AdminSessionController : ControllerBase
    {
        private readonly PlatformAdminSessionStore _platformSessions;

        public AdminSessionController(PlatformAdminSessionStore platformSessions)
        {
            _platformSessions = platformSessions ?? throw new ArgumentNullException(nameof(platformSessions));
        }

        /// <summary>Lightweight admin session probe. Checks the in-memory token only.</summary>
        [HttpGet("platform/session")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(PlatformAdminSessionProbeDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public ActionResult<PlatformAdminSessionProbeDto> GetPlatformSession()
        {
            var authorization = Request.Headers.Authorization.ToString();
            var token = authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? authorization["Bearer ".Length..].Trim()
                : null;
            if (string.IsNullOrWhiteSpace(token) ||
                !_platformSessions.TryGetSession(token, out var session))
            {
                return Unauthorized(new { Message = "Admin sign-in required." });
            }

            return Ok(new PlatformAdminSessionProbeDto
            {
                UserId = session.UserId,
                Role = session.Role,
                SocietyIds = session.SocietyIds,
            });
        }
    }
}
