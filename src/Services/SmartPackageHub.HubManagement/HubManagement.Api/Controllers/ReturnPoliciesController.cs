using HubManagement.Application.Auth.Services;
using HubManagement.Application.ReturnPolicies.Commands;
using HubManagement.Application.ReturnPolicies.DTOs;
using HubManagement.Application.ReturnPolicies.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using SmartPackageHub.Common.ConfigOptions;

namespace SmartPackageHub.HubManagement.Api.Controllers
{
    [ApiController]
    [Route("api/v{version:apiVersion}/return-policies")]
    public sealed class ReturnPoliciesController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly PlatformAdminSessionStore _sessions;

        public ReturnPoliciesController(IMediator mediator, PlatformAdminSessionStore sessions)
        {
            _mediator = mediator;
            _sessions = sessions;
        }

        [HttpGet]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(List<MarketplaceReturnPolicyDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult> List(
            [FromQuery] string? seller,
            [FromQuery] bool includeInactive = false,
            CancellationToken cancellationToken = default)
        {
            var allowInactive = false;
            if (includeInactive)
            {
                if (!TryGetPlatformAdminSession(out _, out var authError))
                    return authError!;
                allowInactive = true;
            }

            var rows = await _mediator.Send(
                new ListMarketplaceReturnPoliciesQuery(seller, allowInactive),
                cancellationToken).ConfigureAwait(false);
            return Ok(rows);
        }

        [HttpPost]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(MarketplaceReturnPolicyDto), StatusCodes.Status201Created)]
        public async Task<ActionResult> Create(
            [FromBody] MarketplaceReturnPolicyInput? request,
            CancellationToken cancellationToken = default)
        {
            if (!TryGetPlatformAdminSession(out var session, out var authError))
                return authError!;
            ArgumentNullException.ThrowIfNull(request);

            var result = await _mediator.Send(
                new CreateMarketplaceReturnPolicyCommand(session!.Role, request),
                cancellationToken).ConfigureAwait(false);
            return MapResult(result);
        }

        [HttpPut("{id:guid}")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(MarketplaceReturnPolicyDto), StatusCodes.Status200OK)]
        public async Task<ActionResult> Update(
            Guid id,
            [FromBody] MarketplaceReturnPolicyInput? request,
            CancellationToken cancellationToken = default)
        {
            if (!TryGetPlatformAdminSession(out var session, out var authError))
                return authError!;
            ArgumentNullException.ThrowIfNull(request);

            var result = await _mediator.Send(
                new UpdateMarketplaceReturnPolicyCommand(id, session!.Role, request),
                cancellationToken).ConfigureAwait(false);
            return MapResult(result);
        }

        [HttpDelete("{id:guid}")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult> Delete(Guid id, CancellationToken cancellationToken = default)
        {
            if (!TryGetPlatformAdminSession(out var session, out var authError))
                return authError!;

            var result = await _mediator.Send(
                new DeleteMarketplaceReturnPolicyCommand(id, session!.Role),
                cancellationToken).ConfigureAwait(false);
            return MapResult(result);
        }

        private bool TryGetPlatformAdminSession(out PlatformAdminSession? session, out ActionResult? error)
        {
            session = null;
            error = null;
            var auth = Request.Headers.Authorization.ToString();
            var token = auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? auth["Bearer ".Length..].Trim()
                : null;
            if (string.IsNullOrWhiteSpace(token) || !_sessions.TryGetSession(token, out session))
            {
                error = Unauthorized(new { Message = "Platform admin sign-in required." });
                return false;
            }

            if (!string.Equals(session!.Role, "PlatformAdmin", StringComparison.OrdinalIgnoreCase))
            {
                error = StatusCode(
                    StatusCodes.Status403Forbidden,
                    new { Message = "Platform admin access is required to manage return policies." });
                return false;
            }

            return true;
        }

        private static ActionResult MapResult(MarketplaceReturnPolicyResult result)
        {
            if (result.StatusCode == StatusCodes.Status201Created)
                return new ObjectResult(result.Policy) { StatusCode = StatusCodes.Status201Created };
            if (result.StatusCode == StatusCodes.Status200OK)
                return result.Policy is not null
                    ? new OkObjectResult(result.Policy)
                    : new OkObjectResult(new { Message = result.Message ?? "Done." });

            return new ObjectResult(new { Message = result.Message ?? "Request failed." })
            {
                StatusCode = result.StatusCode,
            };
        }
    }
}
