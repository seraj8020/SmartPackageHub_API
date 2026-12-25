using HubManagement.Application.Auth.Services;
using HubManagement.Application.Support.DTOs;
using HubManagement.Application.Support.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SmartPackageHub.Common.ConfigOptions;

namespace SmartPackageHub.HubManagement.Api.Controllers
{
    [ApiController]
    [Route("api/v{version:apiVersion}/admin/support")]
    public sealed class AdminSupportController : ControllerBase
    {
        private readonly AdminSupportQueueService _queue;
        private readonly PlatformAdminSessionStore _sessions;
        private readonly DataRightsOptions _rightsOptions;

        public AdminSupportController(
            AdminSupportQueueService queue,
            PlatformAdminSessionStore sessions,
            IOptions<DataRightsOptions> rightsOptions)
        {
            ArgumentNullException.ThrowIfNull(rightsOptions);
            _queue = queue;
            _sessions = sessions;
            _rightsOptions = rightsOptions.Value;
        }

        [HttpGet("sla-targets")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(SupportSlaTargetsDto), StatusCodes.Status200OK)]
        public ActionResult<SupportSlaTargetsDto> SlaTargets()
        {
            if (!TryGetAdminSession(out _, out var error))
                return error!;

            return Ok(new SupportSlaTargetsDto
            {
                RightsSlaDays = Math.Clamp(_rightsOptions.SlaDays, 1, 365),
            });
        }

        [HttpGet("requests")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(IReadOnlyList<AdminSupportQueueItemDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult> List([FromQuery] Guid? societyId, CancellationToken cancellationToken)
        {
            if (!TryGetAdminSession(out var session, out var error))
                return error!;

            var scope = SocietyScope(session!);
            if (societyId.HasValue && scope is not null && !scope.Contains(societyId.Value))
                return StatusCode(StatusCodes.Status403Forbidden, new { Message = "Society access required." });

            var rows = await _queue.ListAsync(scope, societyId, cancellationToken).ConfigureAwait(false);
            return Ok(rows);
        }

        [HttpPost("requests/{ticketId:guid}/first-response")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(SupportRequestDto), StatusCodes.Status200OK)]
        public async Task<ActionResult> FirstResponse(Guid ticketId, CancellationToken cancellationToken)
        {
            if (!TryGetAdminSession(out var session, out var error))
                return error!;

            var result = await _queue.RecordFirstResponseAsync(
                    ticketId,
                    session!.UserId,
                    SocietyScope(session),
                    cancellationToken)
                .ConfigureAwait(false);
            return Map(result);
        }

        [HttpPost("requests/{ticketId:guid}/resolve")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(SupportRequestDto), StatusCodes.Status200OK)]
        public async Task<ActionResult> Resolve(Guid ticketId, CancellationToken cancellationToken)
        {
            if (!TryGetAdminSession(out var session, out var error))
                return error!;

            var result = await _queue.ResolveAsync(
                    ticketId,
                    session!.UserId,
                    SocietyScope(session),
                    cancellationToken)
                .ConfigureAwait(false);
            return Map(result);
        }

        private ActionResult Map(SupportCommandResult result)
        {
            if (!result.Found)
                return NotFound(new { Message = result.Message });
            if (!result.Succeeded || result.Request is null)
            {
                if (string.Equals(result.Message, "Society access required.", StringComparison.Ordinal))
                    return StatusCode(StatusCodes.Status403Forbidden, new { Message = result.Message });
                return BadRequest(new { Message = result.Message });
            }

            return Ok(result.Request);
        }

        private static IReadOnlyCollection<Guid>? SocietyScope(PlatformAdminSession session) =>
            string.Equals(session.Role, "PlatformAdmin", StringComparison.OrdinalIgnoreCase)
                ? null
                : session.SocietyIds;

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
