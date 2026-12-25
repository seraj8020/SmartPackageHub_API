using System.Text;
using HubManagement.Application.Analytics.DTOs;
using HubManagement.Application.Analytics.Queries;
using HubManagement.Application.Auth.Services;
using HubManagement.Application.Societies.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Analytics.Services
{
    public sealed class ResidentDataExportService
    {
        private readonly IMediator _mediator;
        private readonly SocietyOffboardService _offboard;
        private readonly IRepository<DataSubjectRightsRequest> _rights;
        private readonly IRepository<Society> _societies;
        private readonly SensitiveAuditWriter _audit;
        private readonly ResidentDataExportTicketStore _tickets;

        public ResidentDataExportService(
            IMediator mediator,
            SocietyOffboardService offboard,
            IRepository<DataSubjectRightsRequest> rights,
            IRepository<Society> societies,
            SensitiveAuditWriter audit,
            ResidentDataExportTicketStore tickets)
        {
            _mediator = mediator;
            _offboard = offboard;
            _rights = rights;
            _societies = societies;
            _audit = audit;
            _tickets = tickets;
        }

        public static bool CanExport(PlatformAdminSession session)
        {
            ArgumentNullException.ThrowIfNull(session);
            return string.Equals(session.Role, "PlatformAdmin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(session.Role, "Admin", StringComparison.OrdinalIgnoreCase);
        }

        public async Task<ResidentDataExportLinkDto> IssueAuditTrailAsync(
            PlatformAdminSession session,
            Guid? societyScope,
            ConfirmResidentDataExportRequest request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(session);
            ArgumentNullException.ThrowIfNull(request);

            var result = await _mediator
                .Send(
                    new ExportAuditTrailQuery(
                        societyScope,
                        request.Q,
                        request.Courier,
                        request.FromDate,
                        request.ToDate,
                        request.PackageId),
                    cancellationToken)
                .ConfigureAwait(false);

            var societyIds = await ResolveAuditSocietiesAsync(societyScope, cancellationToken).ConfigureAwait(false);
            var exportId = Guid.NewGuid();
            foreach (var societyId in societyIds)
            {
                _audit.Stage(
                    societyId,
                    session.UserId,
                    "ResidentDataExport",
                    exportId,
                    SensitiveAuditActions.AuditTrailExport,
                    new
                    {
                        scope = societyScope is null ? "all-societies" : "society",
                        societyScope,
                        request.PackageId,
                        request.FromDate,
                        request.ToDate,
                        hasQuery = !string.IsNullOrWhiteSpace(request.Q),
                    });
            }

            if (societyIds.Count > 0)
                await _audit.CommitAsync(cancellationToken).ConfigureAwait(false);

            return Store(
                session.UserId,
                result.FileName,
                result.ContentType,
                Encoding.UTF8.GetBytes(result.CsvContent));
        }

        public async Task<(bool Found, bool Succeeded, string? Message, ResidentDataExportLinkDto? Link)> IssueOffboardAsync(
            PlatformAdminSession session,
            Guid societyId,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(session);
            var result = await _offboard.ExportAsync(societyId, session.UserId, cancellationToken).ConfigureAwait(false);
            if (!result.Found)
                return (false, false, result.Message, null);
            if (!result.Succeeded || result.Json is null)
                return (true, false, result.Message, null);

            var link = Store(
                session.UserId,
                result.FileName ?? $"sph-offboard-{societyId:N}.json",
                "application/json",
                Encoding.UTF8.GetBytes(result.Json));
            return (true, true, null, link);
        }

        public async Task<(bool Found, bool Forbidden, string? Message, ResidentDataExportLinkDto? Link)> IssueAccessExportAsync(
            PlatformAdminSession session,
            Guid requestId,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(session);
            var rights = await _rights.GetByIdAsync(requestId).ConfigureAwait(false);
            if (rights is null)
                return (false, false, "Request was not found.", null);

            var allowed = string.Equals(session.Role, "PlatformAdmin", StringComparison.OrdinalIgnoreCase)
                || session.SocietyIds.Contains(rights.SocietyId);
            if (!allowed)
                return (true, true, "Society is outside this admin's scope.", null);

            if (!string.Equals(rights.RequestType, DataSubjectRightsRequest.TypeAccess, StringComparison.Ordinal)
                || string.IsNullOrWhiteSpace(rights.AccessExportJson))
            {
                return (true, false, "No access export is available for this request.", null);
            }

            await _audit.WriteAsync(
                rights.SocietyId,
                session.UserId,
                nameof(DataSubjectRightsRequest),
                rights.Id,
                SensitiveAuditActions.ResidentAccessExportDownloaded,
                new { viewer = "admin", scope = "access-export" },
                cancellationToken).ConfigureAwait(false);

            var link = Store(
                session.UserId,
                $"sph-access-export-{rights.Id:N}.json",
                "application/json",
                Encoding.UTF8.GetBytes(rights.AccessExportJson));
            return (true, false, null, link);
        }

        private ResidentDataExportLinkDto Store(Guid actorUserId, string fileName, string contentType, byte[] content)
        {
            var ticket = _tickets.Issue(actorUserId, fileName, contentType, content);
            return new ResidentDataExportLinkDto
            {
                DownloadPath = $"/api/v2/admin/exports/{ticket.Token}",
                ExpiresAtUtc = ticket.ExpiresAtUtc,
                FileName = ticket.FileName,
            };
        }

        private async Task<IReadOnlyList<Guid>> ResolveAuditSocietiesAsync(
            Guid? societyScope,
            CancellationToken cancellationToken)
        {
            if (societyScope is Guid societyId && societyId != Guid.Empty)
                return [societyId];

            var rows = await _societies.ListAsync(noTracking: true, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return rows.Select(row => row.Id).Where(id => id != Guid.Empty).Distinct().ToList();
        }
    }
}
