using HubManagement.Application.Analytics.Services;
using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed class ListMyDataRightsRequestsQueryHandler
        : IRequestHandler<ListMyDataRightsRequestsQuery, IReadOnlyList<DataSubjectRightsRequestDto>>
    {
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<DataSubjectRightsRequest> _rights;
        private readonly IRepository<Society> _societies;
        private readonly SensitiveAuditWriter _audit;
        private readonly IUnitOfWork _unitOfWork;

        public ListMyDataRightsRequestsQueryHandler(
            IRepository<Resident> residents,
            IRepository<DataSubjectRightsRequest> rights,
            IRepository<Society> societies,
            SensitiveAuditWriter audit,
            IUnitOfWork unitOfWork)
        {
            _residents = residents;
            _rights = rights;
            _societies = societies;
            _audit = audit;
            _unitOfWork = unitOfWork;
        }

        public async Task<IReadOnlyList<DataSubjectRightsRequestDto>> Handle(
            ListMyDataRightsRequestsQuery request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var resident = await _residents.GetByIdAsync(request.ResidentId).ConfigureAwait(false);
            if (resident is null)
                return Array.Empty<DataSubjectRightsRequestDto>();

            var society = await _societies.GetByIdAsync(resident.SocietyId).ConfigureAwait(false);
            var rows = _rights.FetchMulti(r => r.ResidentId == resident.Id, noTracking: true)
                .AsEnumerable()
                .OrderByDescending(r => r.RequestedAtUtc)
                .ToList();
            var exported = false;
            foreach (var row in rows)
            {
                if (string.IsNullOrWhiteSpace(row.AccessExportJson))
                    continue;
                _audit.Stage(
                    resident.SocietyId,
                    resident.UserId,
                    nameof(DataSubjectRightsRequest),
                    row.Id,
                    SensitiveAuditActions.ResidentAccessExportDownloaded,
                    new { viewer = "resident" });
                exported = true;
            }

            if (exported)
                await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);

            return rows
                .Select(r => DataRightsRequestMapper.ToDto(
                    r,
                    new DataRightsMapContext
                    {
                        Resident = resident,
                        TimeZoneId = society?.TimeZoneId,
                        SocietyName = society?.Name,
                        IncludeAccessExport = true,
                    }))
                .ToList();
        }
    }
}
