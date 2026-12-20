using HubManagement.Application.HubResidents.Commands;
using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed class ListSocietyDataRightsRequestsQueryHandler
        : IRequestHandler<ListSocietyDataRightsRequestsQuery, DataRightsListResult>
    {
        private readonly IRepository<DataSubjectRightsRequest> _rights;
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<Society> _societies;

        public ListSocietyDataRightsRequestsQueryHandler(
            IRepository<DataSubjectRightsRequest> rights,
            IRepository<Resident> residents,
            IRepository<Society> societies)
        {
            _rights = rights;
            _residents = residents;
            _societies = societies;
        }

        public async Task<DataRightsListResult> Handle(
            ListSocietyDataRightsRequestsQuery request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (!ErasureAccess.CanDecide(request.Role, request.SocietyIds, request.SocietyId))
            {
                return new DataRightsListResult(
                    false,
                    "You cannot view data-rights requests for this society.",
                    Array.Empty<DataSubjectRightsRequestDto>(),
                    Forbidden: true);
            }

            // Materialize society rows first — EF cannot translate string.Equals(..., StringComparison).
            var rows = _rights.FetchMulti(r => r.SocietyId == request.SocietyId, noTracking: true)
                .ToList();

            if (!string.IsNullOrWhiteSpace(request.Status))
            {
                var status = request.Status.Trim();
                rows = rows
                    .Where(r => string.Equals(r.Status, status, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            if (!string.IsNullOrWhiteSpace(request.RequestType))
            {
                var type = request.RequestType.Trim();
                rows = rows
                    .Where(r => string.Equals(r.RequestType, type, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            var society = await _societies.GetByIdAsync(request.SocietyId).ConfigureAwait(false);
            var residentIds = rows.Select(r => r.ResidentId).Distinct().ToList();
            var residents = residentIds.Count == 0
                ? new Dictionary<Guid, Resident>()
                : _residents.FetchMulti(r => residentIds.Contains(r.Id), noTracking: true)
                    .AsEnumerable()
                    .ToDictionary(r => r.Id);

            var dtos = rows.Select(r =>
            {
                residents.TryGetValue(r.ResidentId, out var resident);
                return DataRightsRequestMapper.ToDto(
                    r,
                    new DataRightsMapContext
                    {
                        Resident = resident,
                        TimeZoneId = society?.TimeZoneId,
                        SocietyName = society?.Name,
                    });
            })
                .OrderByDescending(r => r.Overdue)
                .ThenByDescending(r => r.RequestedAtUtc)
                .ToList();

            return new DataRightsListResult(true, "OK", dtos);
        }
    }
}
