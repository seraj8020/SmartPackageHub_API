using HubManagement.Application.Auth.Services;
using HubManagement.Application.Support.Commands;
using HubManagement.Application.Support.DTOs;
using HubManagement.Application.Support.Queries;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using SmartPackageHub.Common.ConfigOptions;

namespace SmartPackageHub.HubManagement.Api.Controllers
{
    [ApiController]
    [Route("api/v{version:apiVersion}/admin/faqs")]
    public sealed class AdminFaqsController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly PlatformAdminSessionStore _sessions;

        public AdminFaqsController(IMediator mediator, PlatformAdminSessionStore sessions)
        {
            _mediator = mediator;
            _sessions = sessions;
        }

        [HttpGet]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(IReadOnlyList<FaqArticleDto>), StatusCodes.Status200OK)]
        public async Task<ActionResult> List(
            [FromQuery] string? category,
            [FromQuery] string? q,
            CancellationToken cancellationToken)
        {
            if (!TryGetAdminSession(out var session, out var authError))
                return authError!;

            var result = await _mediator.Send(
                new GetAdminFaqsQuery(session!.Role, category, q),
                cancellationToken).ConfigureAwait(false);
            return MapResult(result);
        }

        [HttpPost]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(FaqArticleDto), StatusCodes.Status200OK)]
        public async Task<ActionResult> Create(
            [FromBody] FaqArticleInput? request,
            CancellationToken cancellationToken)
        {
            if (!TryGetAdminSession(out var session, out var authError))
                return authError!;
            ArgumentNullException.ThrowIfNull(request);

            var result = await _mediator.Send(
                new CreateFaqArticleCommand(session!.Role, request),
                cancellationToken).ConfigureAwait(false);
            return MapResult(result, preferArticle: true);
        }

        [HttpPut("{id:guid}")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(FaqArticleDto), StatusCodes.Status200OK)]
        public async Task<ActionResult> Update(
            Guid id,
            [FromBody] FaqArticleInput? request,
            CancellationToken cancellationToken)
        {
            if (!TryGetAdminSession(out var session, out var authError))
                return authError!;
            ArgumentNullException.ThrowIfNull(request);

            var result = await _mediator.Send(
                new UpdateFaqArticleCommand(id, session!.Role, request),
                cancellationToken).ConfigureAwait(false);
            return MapResult(result, preferArticle: true);
        }

        [HttpDelete("{id:guid}")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult> Delete(Guid id, CancellationToken cancellationToken)
        {
            if (!TryGetAdminSession(out var session, out var authError))
                return authError!;

            var result = await _mediator.Send(
                new DeleteFaqArticleCommand(id, session!.Role),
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

        private static ActionResult MapResult(FaqCommandResult result, bool preferArticle = false)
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

            if (preferArticle && result.Article is not null)
                return new OkObjectResult(result.Article);

            return new OkObjectResult(result.Articles);
        }
    }
}
