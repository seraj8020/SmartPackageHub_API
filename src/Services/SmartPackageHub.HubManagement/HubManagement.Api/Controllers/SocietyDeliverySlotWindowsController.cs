using HubManagement.Application.Auth.Services;
using HubManagement.Application.DeliverySlots.Commands;
using HubManagement.Application.DeliverySlots.DTOs;
using HubManagement.Application.DeliverySlots.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using SmartPackageHub.Common.ConfigOptions;

namespace SmartPackageHub.HubManagement.Api.Controllers
{
    [ApiController]
    [Route("api/v{version:apiVersion}/societies/{societyId:guid}/delivery-slot-windows")]
    public sealed class SocietyDeliverySlotWindowsController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly PlatformAdminSessionStore _sessions;

        public SocietyDeliverySlotWindowsController(IMediator mediator, PlatformAdminSessionStore sessions)
        {
            _mediator = mediator;
            _sessions = sessions;
        }

        [HttpGet]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(IReadOnlyList<SocietyDeliverySlotWindowDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> List(Guid societyId, CancellationToken cancellationToken)
        {
            if (!TryGetAdminSession(out var session, out var authError))
                return authError!;

            var result = await _mediator.Send(
                new GetSocietyDeliverySlotWindowsQuery(societyId, session!.Role, session.SocietyIds),
                cancellationToken).ConfigureAwait(false);
            return MapResult(result);
        }

        [HttpPut]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(IReadOnlyList<SocietyDeliverySlotWindowDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> Replace(
            Guid societyId,
            [FromBody] ReplaceSocietyDeliverySlotWindowsRequest? request,
            CancellationToken cancellationToken)
        {
            if (!TryGetAdminSession(out var session, out var authError))
                return authError!;
            ArgumentNullException.ThrowIfNull(request);

            var result = await _mediator.Send(
                new ReplaceSocietyDeliverySlotWindowsCommand(
                    societyId,
                    session!.Role,
                    session.SocietyIds,
                    request),
                cancellationToken).ConfigureAwait(false);
            return MapResult(result);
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

        private static ActionResult MapResult(SocietyDeliverySlotWindowsCommandResult result)
        {
            if (result.Forbidden)
            {
                return new ObjectResult(new { Message = result.Message })
                {
                    StatusCode = StatusCodes.Status403Forbidden,
                };
            }

            if (!result.Found)
                return new NotFoundObjectResult(new { Message = result.Message });

            if (!result.Succeeded)
                return new BadRequestObjectResult(new { Message = result.Message });

            return new OkObjectResult(result.Windows);
        }
    }
}
