using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed class GetMyErasureRequestQueryHandler
        : IRequestHandler<GetMyErasureRequestQuery, DataSubjectErasureRequestDto?>
    {
        private readonly IRepository<DataSubjectErasureRequest> _requests;
        private readonly IRepository<Resident> _residents;

        public GetMyErasureRequestQueryHandler(
            IRepository<DataSubjectErasureRequest> requests,
            IRepository<Resident> residents)
        {
            _requests = requests;
            _residents = residents;
        }

        public async Task<DataSubjectErasureRequestDto?> Handle(
            GetMyErasureRequestQuery request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var rows = _requests.FetchMulti(
                    row => row.ResidentId == request.ResidentId,
                    noTracking: true)
                .ToList();
            var latest = rows.OrderByDescending(row => row.RequestedAtUtc).FirstOrDefault();
            if (latest is null)
                return null;

            var resident = await _residents.GetByIdAsync(request.ResidentId).ConfigureAwait(false);
            return ResidentSoftEraseService.ToDto(latest, resident: resident);
        }
    }
}
