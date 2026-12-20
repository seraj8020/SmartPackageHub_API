using HubManagement.Application.Analytics.Commands;
using HubManagement.Application.Analytics.DTOs;
using HubManagement.Application.Analytics.Queries;
using HubManagement.Application.Analytics.Services;
using HubManagement.Application.Auth.Services;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using SmartPackageHub.Common.ConfigOptions;

namespace SmartPackageHub.HubManagement.Api.Controllers
{
    /// <summary>
    /// Admin dashboard and reports analytics , dashboard pull data at end of the day at 6 PM everyday by runing background services.
    /// Requires Bearer admin session. PlatformAdmin may omit <c>societyId</c> (all societies).
    /// Society Admin is limited to their linked societies.
    /// Dates and rollups use UTC calendar days.
    /// </summary>
    [Route("api/v{version:apiVersion}/analytics")]
    [ApiController]
    public class AnalyticsController : ControllerBase
    {
        private readonly IMediator _mediator;
        private readonly PlatformAdminSessionStore _sessions;
        private readonly ResidentDataExportService _exports;

        public AnalyticsController(
            IMediator mediator,
            PlatformAdminSessionStore sessions,
            ResidentDataExportService exports)
        {
            _mediator = mediator;
            _sessions = sessions;
            _exports = exports;
        }

        /// <summary>
        /// Dashboard KPIs. Received/delivered "today" use only today's AnalyticsDaily rows
        /// (never a prior-day fallback). Pending is a live open-package count.
        /// </summary>
        [HttpGet("dashboard/summary")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(DashboardSummaryDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult> GetDashboardSummary(
            [FromQuery] Guid? societyId,
            CancellationToken cancellationToken)
        {
            if (!TryResolveSocietyScope(societyId, out var scope, out var error))
                return error!;
            var result = await _mediator
                .Send(new GetDashboardSummaryQuery(scope), cancellationToken)
                .ConfigureAwait(false);
            return Ok(result);
        }

        /// <summary>Received vs delivered trend (default last 7 days) from AnalyticsDaily rollups.</summary>
        [HttpGet("dashboard/weekly-trend")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(IReadOnlyList<WeeklyTrendPointDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult> GetWeeklyTrend(
            [FromQuery] Guid? societyId,
            [FromQuery] int days = 7,
            CancellationToken cancellationToken = default)
        {
            if (!TryResolveSocietyScope(societyId, out var scope, out var error))
                return error!;
            var result = await _mediator
                .Send(new GetWeeklyDeliveryTrendQuery(scope, days), cancellationToken)
                .ConfigureAwait(false);
            return Ok(result);
        }

        /// <summary>Courier partner distribution for packages received in the period.</summary>
        [HttpGet("dashboard/courier-split")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(CourierSplitDashboardDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult> GetCourierSplit(
            [FromQuery] Guid? societyId,
            [FromQuery] int days = 7,
            CancellationToken cancellationToken = default)
        {
            if (!TryResolveSocietyScope(societyId, out var scope, out var error))
                return error!;
            var result = await _mediator
                .Send(new GetCourierSplitQuery(scope, days), cancellationToken)
                .ConfigureAwait(false);
            return Ok(result);
        }

        /// <summary>Staff who scanned (received) the most packages in the period.</summary>
        [HttpGet("dashboard/top-scanners")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(TopScannersDashboardDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult> GetTopScanners(
            [FromQuery] Guid? societyId,
            [FromQuery] int days = 30,
            [FromQuery] int take = 5,
            CancellationToken cancellationToken = default)
        {
            if (!TryResolveSocietyScope(societyId, out var scope, out var error))
                return error!;
            var result = await _mediator
                .Send(new GetTopScannersQuery(scope, days, take), cancellationToken)
                .ConfigureAwait(false);
            return Ok(result);
        }

        /// <summary>
        /// Custody activity, newest first. Pass <c>day</c> (UTC) for that calendar day's full feed (up to 500).
        /// Without <c>day</c>, returns a short rolling window.
        /// </summary>
        [HttpGet("dashboard/recent-activity")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(IReadOnlyList<RecentActivityItemDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult> GetRecentActivity(
            [FromQuery] Guid? societyId,
            [FromQuery] int take = 20,
            [FromQuery] DateOnly? day = null,
            CancellationToken cancellationToken = default)
        {
            if (!TryResolveSocietyScope(societyId, out var scope, out var error))
                return error!;
            var effectiveTake = day is null ? take : Math.Max(take, 500);
            var result = await _mediator
                .Send(new GetRecentActivityQuery(scope, effectiveTake, day), cancellationToken)
                .ConfigureAwait(false);
            return Ok(result);
        }

        /// <summary>Search packages by recipient, courier, reference (pkg/AWB/tracking), and received date range.</summary>
        [HttpGet("audit/packages")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(AuditPackageSearchPageDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult> SearchAuditPackages(
            [FromQuery] Guid? societyId,
            [FromQuery] string? q = null,
            [FromQuery] string? courier = null,
            [FromQuery] DateOnly? fromDate = null,
            [FromQuery] DateOnly? toDate = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            CancellationToken cancellationToken = default)
        {
            if (!TryResolveSocietyScope(societyId, out var scope, out var error))
                return error!;
            if (fromDate is DateOnly from && toDate is DateOnly to && from > to)
                return BadRequest(new { message = "fromDate cannot be after toDate." });
            if (page < 1 || pageSize < 1 || pageSize > 100)
                return BadRequest(new { message = "page must be positive and pageSize must be between 1 and 100." });

            var result = await _mediator
                .Send(new SearchAuditPackagesQuery(scope, q, courier, fromDate, toDate, page, pageSize), cancellationToken)
                .ConfigureAwait(false);
            return Ok(result);
        }

        /// <summary>Search sensitive mailroom audit events by society, action, entity, actor, or date.</summary>
        [HttpGet("audit/events")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(SensitiveAuditEventPageDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult> SearchSensitiveAuditEvents(
            [FromQuery] Guid? societyId,
            [FromQuery] string? q = null,
            [FromQuery] string? action = null,
            [FromQuery] Guid? entityId = null,
            [FromQuery] DateOnly? fromDate = null,
            [FromQuery] DateOnly? toDate = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            CancellationToken cancellationToken = default)
        {
            if (!TryResolveSocietyScope(societyId, out var scope, out var error))
                return error!;
            if (fromDate is DateOnly from && toDate is DateOnly to && from > to)
                return BadRequest(new { message = "fromDate cannot be after toDate." });
            if (page < 1 || pageSize < 1 || pageSize > 100)
                return BadRequest(new { message = "page must be positive and pageSize must be between 1 and 100." });

            var result = await _mediator
                .Send(
                    new SearchSensitiveAuditEventsQuery(scope, q, action, entityId, fromDate, toDate, page, pageSize),
                    cancellationToken)
                .ConfigureAwait(false);
            return Ok(result);
        }

        /// <summary>Full custody history for one package (searchable audit trail detail).</summary>
        [HttpGet("audit/packages/{packageId:guid}/timeline")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(PackageAuditTimelineDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        public async Task<ActionResult> GetPackageAuditTimeline(
            Guid packageId,
            [FromQuery] Guid? societyId = null,
            CancellationToken cancellationToken = default)
        {
            if (!TryResolveSocietyScope(societyId, out var scope, out var error))
                return error!;
            var result = await _mediator
                .Send(new GetPackageAuditTimelineQuery(packageId, scope), cancellationToken)
                .ConfigureAwait(false);
            if (result is null)
                return NotFound(new { message = "Package was not found." });
            return Ok(result);
        }

        /// <summary>
        /// Direct CSV download is disabled. Confirm the personal-data export, then redeem the short-lived link.
        /// </summary>
        [HttpGet("audit/packages/export")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public ActionResult ExportAuditTrail()
        {
            if (!TryGetExportSession(out _, out var error))
                return error!;
            return BadRequest(new { Message = "Confirm the personal-data download before exporting." });
        }

        /// <summary>
        /// Confirmed CSV export of custody history. Returns a short-lived download link.
        /// Pass <c>packageId</c> to export one package timeline only.
        /// </summary>
        [HttpPost("audit/packages/export")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(ResidentDataExportLinkDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult> ConfirmAuditTrailExport(
            [FromBody] ConfirmResidentDataExportRequest? body,
            CancellationToken cancellationToken = default)
        {
            if (body is null || !body.Confirmed)
                return BadRequest(new { Message = "Confirm the personal-data download before exporting." });
            if (!TryResolveSocietyScope(body.SocietyId, out var scope, out var error))
                return error!;
            if (!TryGetExportSession(out var session, out error))
                return error!;
            if (body.FromDate is DateOnly from && body.ToDate is DateOnly to && from > to)
                return BadRequest(new { message = "fromDate cannot be after toDate." });

            var link = await _exports
                .IssueAuditTrailAsync(session!, scope, body, cancellationToken)
                .ConfigureAwait(false);
            return Ok(link);
        }

        /// <summary>Package rows matching a received or delivered daily dashboard rollup.</summary>
        [HttpGet("dashboard/metric-packages")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(DashboardMetricPackagesPageDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult> GetDashboardMetricPackages(
            [FromQuery] Guid? societyId,
            [FromQuery] DateOnly? day,
            [FromQuery] string metric = "received",
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            CancellationToken cancellationToken = default)
        {
            if (!TryResolveSocietyScope(societyId, out var scope, out var error))
                return error!;
            if (day == DateOnly.MaxValue)
                return BadRequest(new { message = "day must be earlier than 9999-12-31." });
            if (metric is not ("received" or "delivered" or "pending") &&
                !string.Equals(metric, "received", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(metric, "delivered", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(metric, "pending", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { message = "metric must be received, delivered, or pending." });
            if (page < 1 || pageSize < 1 || pageSize > 100)
                return BadRequest(new { message = "page must be positive and pageSize must be between 1 and 100." });
            var result = await _mediator
                .Send(new GetDashboardMetricPackagesQuery(scope, day, metric, page, pageSize), cancellationToken)
                .ConfigureAwait(false);
            return Ok(result);
        }

        /// <summary>
        /// Reports summary KPIs for 7 / 30 / 90 days.
        /// Total packages = received in range; avg hold = mean delivery lag in days;
        /// member pickup rate = delivered/received × 100.
        /// </summary>
        [HttpGet("reports/summary")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(ReportsSummaryDto), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult> GetReportsSummary(
            [FromQuery] int days = 7,
            [FromQuery] Guid? societyId = null,
            CancellationToken cancellationToken = default)
        {
            if (!TryResolveSocietyScope(societyId, out var scope, out var error))
                return error!;
            var result = await _mediator
                .Send(new GetReportsSummaryQuery(days, scope), cancellationToken)
                .ConfigureAwait(false);
            return Ok(result);
        }

        /// <summary>Packages by day: received / delivered / pending for the range, using daily rollups.</summary>
        [HttpGet("reports/daily")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(IReadOnlyList<ReportsDailyPointDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult> GetReportsDaily(
            [FromQuery] int days = 7,
            [FromQuery] Guid? societyId = null,
            CancellationToken cancellationToken = default)
        {
            if (!TryResolveSocietyScope(societyId, out var scope, out var error))
                return error!;
            var result = await _mediator
                .Send(new GetReportsDailySeriesQuery(days, scope), cancellationToken)
                .ConfigureAwait(false);
            return Ok(result);
        }

        /// <summary>Per-society performance for the range (platform sees all; society filter optional).</summary>
        [HttpGet("reports/society-performance")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(IReadOnlyList<SocietyPerformanceDto>), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult> GetSocietyPerformance(
            [FromQuery] int days = 7,
            [FromQuery] Guid? societyId = null,
            CancellationToken cancellationToken = default)
        {
            if (!TryResolveSocietyScope(societyId, out var scope, out var error))
                return error!;
            var result = await _mediator
                .Send(new GetSocietyPerformanceQuery(days, scope), cancellationToken)
                .ConfigureAwait(false);
            return Ok(result);
        }

        /// <summary>CSV export of summary, daily series, and society performance.</summary>
        [HttpGet("reports/export")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult> ExportReports(
            [FromQuery] int days = 7,
            [FromQuery] Guid? societyId = null,
            CancellationToken cancellationToken = default)
        {
            if (!TryResolveSocietyScope(societyId, out var scope, out var error))
                return error!;
            var result = await _mediator
                .Send(new ExportReportsQuery(days, scope), cancellationToken)
                .ConfigureAwait(false);
            var bytes = System.Text.Encoding.UTF8.GetBytes(result.CsvContent);
            return File(bytes, result.ContentType, result.FileName);
        }

        /// <summary>
        /// Manually trigger AnalyticsDaily rollup for a day (default: today UTC).
        /// Platform admin only. The worker runs once daily after its configured UTC hour.
        /// </summary>
        [HttpPost("rollup")]
        [MapToApiVersion(ApiVersions.V2)]
        [ProducesResponseType(typeof(RollupAnalyticsDailyResult), StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        public async Task<ActionResult> Rollup(
            [FromQuery] DateOnly? day = null,
            [FromQuery] Guid? societyId = null,
            CancellationToken cancellationToken = default)
        {
            if (!TryGetAdminSession(out var session, out var error))
                return error!;
            if (!string.Equals(session!.Role, "PlatformAdmin", StringComparison.OrdinalIgnoreCase))
                return StatusCode(StatusCodes.Status403Forbidden, new { Message = "Platform admin only." });

            var result = await _mediator
                .Send(new RollupAnalyticsDailyCommand(day, societyId), cancellationToken)
                .ConfigureAwait(false);
            return Ok(result);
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

            return true;
        }

        private bool TryGetExportSession(out PlatformAdminSession? session, out ActionResult? error)
        {
            if (!TryGetAdminSession(out session, out error))
                return false;
            if (!ResidentDataExportService.CanExport(session!))
            {
                error = StatusCode(StatusCodes.Status403Forbidden, new { Message = "Export permission is required." });
                return false;
            }

            return true;
        }

        /// <summary>
        /// PlatformAdmin: null scope = all societies; optional societyId filter allowed.
        /// Admin: must use a linked society (defaults to first linked society when omitted).
        /// </summary>
        private bool TryResolveSocietyScope(
            Guid? requestedSocietyId,
            out Guid? effectiveSocietyId,
            out ActionResult? error)
        {
            effectiveSocietyId = null;
            error = null;
            if (!TryGetAdminSession(out var session, out error))
                return false;

            var isPlatform = string.Equals(session!.Role, "PlatformAdmin", StringComparison.OrdinalIgnoreCase);
            if (isPlatform)
            {
                effectiveSocietyId = requestedSocietyId is null || requestedSocietyId == Guid.Empty
                    ? null
                    : requestedSocietyId;
                return true;
            }

            if (session.SocietyIds.Count == 0)
            {
                error = StatusCode(StatusCodes.Status403Forbidden, new { Message = "No society linked to this admin." });
                return false;
            }

            if (requestedSocietyId is null || requestedSocietyId == Guid.Empty)
            {
                effectiveSocietyId = session.SocietyIds[0];
                return true;
            }

            if (!session.SocietyIds.Contains(requestedSocietyId.Value))
            {
                error = StatusCode(StatusCodes.Status403Forbidden, new { Message = "Society is outside this admin's scope." });
                return false;
            }

            effectiveSocietyId = requestedSocietyId;
            return true;
        }
    }
}
