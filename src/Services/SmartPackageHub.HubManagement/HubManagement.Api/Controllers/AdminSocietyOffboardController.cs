using System.Text;
using HubManagement.Application.Auth.Services;
using HubManagement.Application.Societies.DTOs;
using HubManagement.Application.Societies.Services;
using Microsoft.AspNetCore.Mvc;
using SmartPackageHub.Common.ConfigOptions;

namespace SmartPackageHub.HubManagement.Api.Controllers
{
    [ApiController]
    [Route("api/v{version:apiVersion}/admin/societies/{societyId:guid}/offboard")]
    public sealed class AdminSocietyOffboardController : ControllerBase
    {
        private readonly SocietyOffboardService _offboard;
        private readonly PlatformAdminSessionStore _sessions;

        public AdminSocietyOffboardController(
            SocietyOffboardService offboard,
            PlatformAdminSessionStore sessions)
        {
            _offboard = offboard;
            _sessions = sessions;
        }

        [HttpGet]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(SocietyOffboardStatusDto), StatusCodes.Status200OK)]
        public async Task<ActionResult> Status(Guid societyId, CancellationToken cancellationToken)
        {
            if (!TryGetAdminSession(out var session, out var error))
                return error!;
            if (!CanView(session!, societyId))
                return StatusCode(StatusCodes.Status403Forbidden, new { Message = "Society access required." });

            var status = await _offboard.GetStatusAsync(societyId, cancellationToken).ConfigureAwait(false);
            return status is null ? NotFound(new { Message = "Society was not found." }) : Ok(status);
        }

        [HttpGet("audit")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(IReadOnlyList<SocietyOffboardAuditDto>), StatusCodes.Status200OK)]
        public ActionResult Audit(Guid societyId)
        {
            if (!TryGetAdminSession(out var session, out var error))
                return error!;
            if (!CanView(session!, societyId))
                return StatusCode(StatusCodes.Status403Forbidden, new { Message = "Society access required." });

            return Ok(_offboard.ListAudit(societyId));
        }

        [HttpPost("export")]
        [MapToApiVersion(ApiVersions.V2)]
        public async Task<ActionResult> Export(Guid societyId, CancellationToken cancellationToken)
        {
            if (!TryGetPlatformAdmin(out var session, out var error))
                return error!;

            var result = await _offboard.ExportAsync(societyId, session!.UserId, cancellationToken)
                .ConfigureAwait(false);
            if (!result.Found)
                return NotFound(new { Message = result.Message });
            if (!result.Succeeded || result.Json is null)
                return BadRequest(new { Message = result.Message });

            var bytes = Encoding.UTF8.GetBytes(result.Json);
            return File(bytes, "application/json", result.FileName);
        }

        [HttpPost("cool-off")]
        [MapToApiVersion(ApiVersions.V2)]
        public async Task<ActionResult> StartCoolOff(
            Guid societyId,
            [FromBody] StartSocietyCoolOffRequest? body,
            CancellationToken cancellationToken)
        {
            if (!TryGetPlatformAdmin(out var session, out var error))
                return error!;

            var result = await _offboard.StartCoolOffAsync(
                    societyId,
                    session!.UserId,
                    body?.ConfirmSocietyName ?? string.Empty,
                    body?.CoolOffDays,
                    cancellationToken)
                .ConfigureAwait(false);
            return Map(result);
        }

        [HttpPost("wipe")]
        [MapToApiVersion(ApiVersions.V2)]
        public async Task<ActionResult> Wipe(
            Guid societyId,
            [FromBody] WipeSocietyOffboardRequest? body,
            CancellationToken cancellationToken)
        {
            if (!TryGetPlatformAdmin(out var session, out var error))
                return error!;

            var result = await _offboard.WipeAsync(
                    societyId,
                    session!.UserId,
                    body?.ConfirmSocietyName ?? string.Empty,
                    cancellationToken)
                .ConfigureAwait(false);
            return Map(result);
        }

        private ActionResult Map(SocietyOffboardCommandResult result)
        {
            if (!result.Found)
                return NotFound(new { Message = result.Message });
            if (!result.Succeeded)
                return BadRequest(new { Message = result.Message });
            return Ok(result.Status);
        }

        private static bool CanView(PlatformAdminSession session, Guid societyId)
        {
            if (string.Equals(session.Role, "PlatformAdmin", StringComparison.OrdinalIgnoreCase))
                return true;
            return string.Equals(session.Role, "Admin", StringComparison.OrdinalIgnoreCase)
                && session.SocietyIds.Any(id => id == societyId);
        }

        private bool TryGetPlatformAdmin(out PlatformAdminSession? session, out ActionResult? error)
        {
            if (!TryGetAdminSession(out session, out error))
                return false;
            if (!string.Equals(session!.Role, "PlatformAdmin", StringComparison.OrdinalIgnoreCase))
            {
                error = StatusCode(StatusCodes.Status403Forbidden, new { Message = "Platform admin confirmation is required." });
                return false;
            }

            return true;
        }

        private bool TryGetAdminSession(out PlatformAdminSession? session, out ActionResult? error)
        {
            session = null;
            error = null;
            var auth = Request.Headers.Authorization.ToString();
            var token = auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? auth["Bearer ".Length..].Trim()
                : null;
            if (string.IsNullOrWhiteSpace(token) || !_sessions.TryGetSession(token, out session))
            {
                error = Unauthorized(new { Message = "Admin sign-in required." });
                return false;
            }

            if (!string.Equals(session!.Role, "PlatformAdmin", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(session.Role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                error = StatusCode(StatusCodes.Status403Forbidden, new { Message = "Admin access required." });
                return false;
            }

            return true;
        }
    }
}
