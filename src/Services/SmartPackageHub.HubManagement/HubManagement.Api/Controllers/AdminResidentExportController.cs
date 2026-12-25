using HubManagement.Application.Analytics.Services;
using HubManagement.Application.Auth.Services;
using Microsoft.AspNetCore.Mvc;
using SmartPackageHub.Common.ConfigOptions;

namespace SmartPackageHub.HubManagement.Api.Controllers
{
    [ApiController]
    [Route("api/v{version:apiVersion}/admin/exports")]
    public sealed class AdminResidentExportController : ControllerBase
    {
        private readonly ResidentDataExportTicketStore _tickets;
        private readonly PlatformAdminSessionStore _sessions;

        public AdminResidentExportController(
            ResidentDataExportTicketStore tickets,
            PlatformAdminSessionStore sessions)
        {
            _tickets = tickets;
            _sessions = sessions;
        }

        /// <summary>Redeem a short-lived resident-data export link. Single use. Requires the issuing admin session.</summary>
        [HttpGet("{token}")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public ActionResult Download(string token)
        {
            if (!TryGetExportSession(out var session, out var error))
                return error!;
            if (!_tickets.TryRedeem(token, session!.UserId, out var ticket) || ticket is null)
                return NotFound(new { Message = "This download link is invalid, expired, or already used." });

            Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            Response.Headers.Pragma = "no-cache";
            return File(ticket.GetContent(), ticket.ContentType, ticket.FileName);
        }

        private bool TryGetExportSession(out PlatformAdminSession? session, out ActionResult? error)
        {
            session = null;
            error = null;
            var auth = Request.Headers.Authorization.ToString();
            var bearer = auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase)
                ? auth["Bearer ".Length..].Trim()
                : null;
            if (string.IsNullOrWhiteSpace(bearer) || !_sessions.TryGetSession(bearer, out session))
            {
                error = Unauthorized(new { Message = "Admin sign-in required." });
                return false;
            }

            if (!ResidentDataExportService.CanExport(session!))
            {
                error = StatusCode(StatusCodes.Status403Forbidden, new { Message = "Export permission is required." });
                return false;
            }

            return true;
        }
    }
}
