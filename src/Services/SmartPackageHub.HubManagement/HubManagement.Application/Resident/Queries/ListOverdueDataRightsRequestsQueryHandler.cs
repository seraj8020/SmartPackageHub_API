using HubManagement.Application.HubResidents.Commands;
using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using Microsoft.Extensions.Options;
using SmartPackageHub.Applications.Abstractions.Repositories;
using SmartPackageHub.Common.ConfigOptions;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed class ListOverdueDataRightsRequestsQueryHandler
        : IRequestHandler<ListOverdueDataRightsRequestsQuery, DataRightsListResult>
    {
        private readonly IRepository<DataSubjectRightsRequest> _rights;
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<Society> _societies;
        private readonly DataRightsOptions _options;

        public ListOverdueDataRightsRequestsQueryHandler(
            IRepository<DataSubjectRightsRequest> rights,
            IRepository<Resident> residents,
            IRepository<Society> societies,
            IOptions<DataRightsOptions> options)
        {
            _rights = rights;
            _residents = residents;
            _societies = societies;
            ArgumentNullException.ThrowIfNull(options);
            _options = options.Value;
        }

        public Task<DataRightsListResult> Handle(
            ListOverdueDataRightsRequestsQuery request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var platformAdmin = string.Equals(request.Role, "PlatformAdmin", StringComparison.OrdinalIgnoreCase);
            if (!platformAdmin && request.SocietyIds.Count == 0)
            {
                return Task.FromResult(new DataRightsListResult(
                    false,
                    "You cannot view overdue data-rights requests.",
                    Array.Empty<DataSubjectRightsRequestDto>(),
                    Forbidden: true));
            }

            if (request.SocietyId is Guid societyId && societyId != Guid.Empty
                && !ErasureAccess.CanDecide(request.Role, request.SocietyIds, societyId))
            {
                return Task.FromResult(new DataRightsListResult(
                    false,
                    "You cannot view data-rights requests for this society.",
                    Array.Empty<DataSubjectRightsRequestDto>(),
                    Forbidden: true));
            }

            var rows = _rights.FetchMulti(
                    r => r.Status == DataSubjectRightsRequest.StatusOpen
                         || r.Status == DataSubjectRightsRequest.StatusInProgress,
                    noTracking: true)
                .ToList();

            if (request.SocietyId is Guid scoped && scoped != Guid.Empty)
                rows = rows.Where(r => r.SocietyId == scoped).ToList();
            else if (!platformAdmin)
                rows = rows.Where(r => request.SocietyIds.Contains(r.SocietyId)).ToList();

            var societies = _societies.FetchMulti(noTracking: true)
                .AsEnumerable()
                .OrderBy(item => item.Id)
                .ToDictionary(item => item.Id);
            var now = DateTime.UtcNow;
            var acknowledgeDays = DataRightsTimeline.AcknowledgeBusinessDays(_options);
            var fulfilDays = DataRightsTimeline.FulfilDays(_options);

            var overdue = new List<DataSubjectRightsRequestDto>();
            foreach (var row in rows.OrderBy(r => r.RequestedAtUtc))
            {
                societies.TryGetValue(row.SocietyId, out var society);
                var dto = DataRightsRequestMapper.ToDto(
                    row,
                    new DataRightsMapContext
                    {
                        TimeZoneId = society?.TimeZoneId,
                        AcknowledgeBusinessDays = acknowledgeDays,
                        FulfilDays = fulfilDays,
                        SocietyName = society?.Name,
                        NowUtc = now,
                    });
                if (dto.Overdue)
                    overdue.Add(dto);
            }

            var residentIds = overdue.Select(item => item.ResidentId).Distinct().ToList();
            var residents = residentIds.Count == 0
                ? new Dictionary<Guid, Resident>()
                : _residents.FetchMulti(r => residentIds.Contains(r.Id), noTracking: true)
                    .AsEnumerable()
                    .ToDictionary(r => r.Id);

            var named = overdue.Select(item =>
            {
                residents.TryGetValue(item.ResidentId, out var resident);
                if (resident is null)
                    return item;
                return new DataSubjectRightsRequestDto
                {
                    Id = item.Id,
                    ResidentId = item.ResidentId,
                    SocietyId = item.SocietyId,
                    RequestType = item.RequestType,
                    Status = item.Status,
                    Detail = item.Detail,
                    RequestPayloadJson = item.RequestPayloadJson,
                    RequestedAtUtc = item.RequestedAtUtc,
                    ReceivedAtUtc = item.ReceivedAtUtc,
                    AcknowledgeDueAtUtc = item.AcknowledgeDueAtUtc,
                    AcknowledgedAtUtc = item.AcknowledgedAtUtc,
                    StartedAtUtc = item.StartedAtUtc,
                    CompletedAtUtc = item.CompletedAtUtc,
                    SlaDueAtUtc = item.SlaDueAtUtc,
                    DueByUtc = item.DueByUtc,
                    SlaPaused = item.SlaPaused,
                    SlaRemainingMinutes = item.SlaRemainingMinutes,
                    SlaPausedTotalMinutes = item.SlaPausedTotalMinutes,
                    SlaPausedAtUtc = item.SlaPausedAtUtc,
                    SlaResumedAtUtc = item.SlaResumedAtUtc,
                    DecidedByUserId = item.DecidedByUserId,
                    DecidedAtUtc = item.DecidedAtUtc,
                    DecisionNote = item.DecisionNote,
                    Outcome = item.Outcome,
                    AdminNotes = item.AdminNotes,
                    LinkedErasureRequestId = item.LinkedErasureRequestId,
                    ResidentName = resident.FullName,
                    ResidentPhone = resident.PhoneNumber,
                    SocietyName = item.SocietyName,
                    AcknowledgementOverdue = item.AcknowledgementOverdue,
                    FulfilmentOverdue = item.FulfilmentOverdue,
                    Overdue = item.Overdue,
                    AcknowledgeTarget = item.AcknowledgeTarget,
                    FulfilTarget = item.FulfilTarget,
                    AccessExportGeneratedAtUtc = item.AccessExportGeneratedAtUtc,
                };
            }).ToList();

            return Task.FromResult(new DataRightsListResult(true, "OK", named));
        }
    }
}
