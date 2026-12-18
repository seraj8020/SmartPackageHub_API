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

        public ListMyDataRightsRequestsQueryHandler(
            IRepository<Resident> residents,
            IRepository<DataSubjectRightsRequest> rights)
        {
            _residents = residents;
            _rights = rights;
        }

        public async Task<IReadOnlyList<DataSubjectRightsRequestDto>> Handle(
            ListMyDataRightsRequestsQuery request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var resident = await _residents.GetByIdAsync(request.ResidentId).ConfigureAwait(false);
            if (resident is null)
                return Array.Empty<DataSubjectRightsRequestDto>();

            return _rights.FetchMulti(r => r.ResidentId == resident.Id, noTracking: true)
                .AsEnumerable()
                .OrderByDescending(r => r.RequestedAtUtc)
                .Select(r => DataRightsRequestMapper.ToDto(r, resident))
                .ToList();
        }
    }
}
