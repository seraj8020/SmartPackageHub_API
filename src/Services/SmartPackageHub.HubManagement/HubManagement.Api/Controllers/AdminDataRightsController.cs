using HubManagement.Application.Analytics.DTOs;
using HubManagement.Application.Analytics.Services;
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
    public sealed class AdminDataRightsController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly PlatformAdminSessionStore _sessions;
        private readonly ResidentDataExportService _exports;

        public AdminDataRightsController(
            IMediator mediator,
            PlatformAdminSessionStore sessions,
            ResidentDataExportService exports)
        {
            _mediator = mediator;
            _sessions = sessions;
            _exports = exports;
        }

        [HttpGet("societies/{societyId:guid}/data-rights-requests")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(IReadOnlyList<DataSubjectRightsRequestDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult> List(
            Guid societyId,
            [FromQuery] string? status,
            [FromQuery] string? requestType,
            CancellationToken cancellationToken)
        {
            if (!TryGetAdminSession(out var session, out var authError))
                return authError!;

            var result = await _mediator.Send(
                    new ListSocietyDataRightsRequestsQuery(
                        societyId,
                        session!.Role,
                        session.SocietyIds,
                        status,
                        requestType),
                    cancellationToken)
                .ConfigureAwait(false);

            if (result.Forbidden)
                return StatusCode(StatusCodes.Status403Forbidden, new { Message = result.Message });
            if (!result.Succeeded)
                return BadRequest(new { Message = result.Message });

            return Ok(result.Items);
        }

        [HttpGet("data-rights-requests/overdue")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(IReadOnlyList<DataSubjectRightsRequestDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult> ListOverdue(
            [FromQuery] Guid? societyId,
            CancellationToken cancellationToken)
        {
            if (!TryGetAdminSession(out var session, out var authError))
                return authError!;

            var result = await _mediator.Send(
                    new ListOverdueDataRightsRequestsQuery(
                        societyId,
                        session!.Role,
                        session.SocietyIds),
                    cancellationToken)
                .ConfigureAwait(false);

            if (result.Forbidden)
                return StatusCode(StatusCodes.Status403Forbidden, new { Message = result.Message });
            if (!result.Succeeded)
                return BadRequest(new { Message = result.Message });

            return Ok(result.Items);
        }

        [HttpPost("data-rights-requests/{id:guid}/acknowledge")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(DataSubjectRightsRequestDto), StatusCodes.Status200OK)]
        public async Task<ActionResult> Acknowledge(Guid id, CancellationToken cancellationToken)
        {
            if (!TryGetAdminSession(out var session, out var authError))
                return authError!;

            var result = await _mediator.Send(
                    new AcknowledgeDataRightsRequestCommand(
                        id,
                        session!.UserId,
                        session.Role,
                        session.SocietyIds),
                    cancellationToken)
                .ConfigureAwait(false);

            return Map(result);
        }

        [HttpPost("data-rights-requests/{id:guid}/complete")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(DataSubjectRightsRequestDto), StatusCodes.Status200OK)]
        public async Task<ActionResult> Complete(
            Guid id,
            [FromBody] DecideDataRightsRequestDto? body,
            CancellationToken cancellationToken)
        {
            if (!TryGetAdminSession(out var session, out var authError))
                return authError!;

            var result = await _mediator.Send(
                    new CompleteDataRightsRequestCommand(
                        id,
                        session!.UserId,
                        session.Role,
                        session.SocietyIds,
                        body?.Note,
                        body?.FullName,
                        body?.PhoneNumber,
                        body?.TowerWing,
                        body?.FlatNumber),
                    cancellationToken)
                .ConfigureAwait(false);

            return Map(result);
        }

        [HttpPost("data-rights-requests/{id:guid}/access-export")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(ResidentDataExportLinkDto), StatusCodes.Status200OK)]
        public async Task<ActionResult> IssueAccessExport(
            Guid id,
            [FromBody] ConfirmResidentDataExportRequest? body,
            CancellationToken cancellationToken)
        {
            if (!TryGetAdminSession(out var session, out var authError))
                return authError!;
            if (body is null || !body.Confirmed)
                return BadRequest(new { Message = "Confirm the personal-data download before exporting." });

            var result = await _exports.IssueAccessExportAsync(session!, id, cancellationToken)
                .ConfigureAwait(false);
            if (!result.Found)
                return NotFound(new { Message = result.Message });
            if (result.Forbidden)
                return StatusCode(StatusCodes.Status403Forbidden, new { Message = result.Message });
            if (result.Link is null)
                return BadRequest(new { Message = result.Message });
            return Ok(result.Link);
        }

        [HttpPost("data-rights-requests/{id:guid}/reject")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(DataSubjectRightsRequestDto), StatusCodes.Status200OK)]
        public async Task<ActionResult> Reject(
            Guid id,
            [FromBody] DecideDataRightsRequestDto? body,
            CancellationToken cancellationToken)
        {
            if (!TryGetAdminSession(out var session, out var authError))
                return authError!;

            var result = await _mediator.Send(
                    new RejectDataRightsRequestCommand(
                        id,
                        session!.UserId,
                        session.Role,
                        session.SocietyIds,
                        body?.Note),
                    cancellationToken)
                .ConfigureAwait(false);

            return Map(result);
        }

        private ActionResult Map(DataRightsCommandResult result)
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
