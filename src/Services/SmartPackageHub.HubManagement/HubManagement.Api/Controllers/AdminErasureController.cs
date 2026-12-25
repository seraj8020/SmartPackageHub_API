using HubManagement.Application.Auth.Services;
using HubManagement.Application.HubResidents.Commands;
using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Application.HubResidents.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using SmartPackageHub.Common.ConfigOptions;

namespace SmartPackageHub.HubManagement.Api.Controllers
{
    [ApiController]
    [Route("api/v{version:apiVersion}/admin")]
    public sealed class AdminErasureController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly PlatformAdminSessionStore _sessions;

        public AdminErasureController(IMediator mediator, PlatformAdminSessionStore sessions)
        {
            _mediator = mediator;
            _sessions = sessions;
        }

        [HttpGet("societies/{societyId:guid}/erasure-requests")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(IReadOnlyList<DataSubjectErasureRequestDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult> List(
            Guid societyId,
            [FromQuery] string? status,
            CancellationToken cancellationToken)
        {
            if (!TryGetAdminSession(out var session, out var authError))
                return authError!;

            var result = await _mediator.Send(
                    new ListSocietyErasureRequestsQuery(
                        societyId,
                        session!.Role,
                        session.SocietyIds,
                        status),
                    cancellationToken)
                .ConfigureAwait(false);

            if (result.Forbidden)
                return StatusCode(StatusCodes.Status403Forbidden, new { Message = result.Message });
            if (!result.Succeeded)
                return BadRequest(new { Message = result.Message });

            return Ok(result.Items);
        }

        [HttpPost("erasure-requests/{id:guid}/approve")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(DataSubjectErasureRequestDto), StatusCodes.Status200OK)]
        public async Task<ActionResult> Approve(
            Guid id,
            [FromBody] DecideErasureRequestDto? body,
            CancellationToken cancellationToken)
        {
            if (!TryGetAdminSession(out var session, out var authError))
                return authError!;

            var result = await _mediator.Send(
                    new ApproveErasureRequestCommand(
                        id,
                        session!.UserId,
                        session.Role,
                        session.SocietyIds,
                        body?.Note),
                    cancellationToken)
                .ConfigureAwait(false);

            return MapDecision(result);
        }

        [HttpPost("erasure-requests/{id:guid}/reject")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(DataSubjectErasureRequestDto), StatusCodes.Status200OK)]
        public async Task<ActionResult> Reject(
            Guid id,
            [FromBody] DecideErasureRequestDto? body,
            CancellationToken cancellationToken)
        {
            if (!TryGetAdminSession(out var session, out var authError))
                return authError!;

            var result = await _mediator.Send(
                    new RejectErasureRequestCommand(
                        id,
                        session!.UserId,
                        session.Role,
                        session.SocietyIds,
                        body?.Note),
                    cancellationToken)
                .ConfigureAwait(false);

            return MapDecision(result);
        }

        private ActionResult MapDecision(ErasureCommandResult result)
        {
            if (result.Forbidden)
                return StatusCode(StatusCodes.Status403Forbidden, new { Message = result.Message });
            if (result.NotFound)
                return NotFound(new { Message = result.Message });
            if (!result.Succeeded || result.Request is null)
                return BadRequest(new { Message = result.Message });
            return Ok(result.Request);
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
