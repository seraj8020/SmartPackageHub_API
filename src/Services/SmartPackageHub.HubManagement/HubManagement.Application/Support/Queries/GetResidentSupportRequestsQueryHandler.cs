using AutoMapper;
using HubManagement.Application.Support.DTOs;
using HubManagement.Application.Support.Services;
using HubManagement.Core.Hubs.Entities;
using SmartPackageHub.Applications.Abstractions.Queries;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Support.Queries
{
    public sealed class GetResidentSupportRequestsQueryHandler
        : QueryHandler<GetResidentSupportRequestsQuery, List<SupportRequestDto>?>
    {
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<SupportRequest> _requests;
        private readonly IRepository<Society> _societies;
        private readonly SupportTicketSlaService _sla;

        public GetResidentSupportRequestsQueryHandler(
            IMapper mapper,
            IRepository<Resident> residents,
            IRepository<SupportRequest> requests,
            IRepository<Society> societies,
            SupportTicketSlaService sla) : base(mapper)
        {
            _residents = residents;
            _requests = requests;
            _societies = societies;
            _sla = sla;
        }

        protected override async Task<List<SupportRequestDto>?> HandleAsync(
            GetResidentSupportRequestsQuery request)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (request.ResidentId == Guid.Empty)
                return null;

            var resident = await _residents.GetByIdAsync(request.ResidentId).ConfigureAwait(false);
            if (resident is null)
                return null;

            var society = await _societies.GetByIdAsync(resident.SocietyId).ConfigureAwait(false);
            var rows = await _requests.ListAsync(
                item => item.ResidentId == resident.Id,
                noTracking: true).ConfigureAwait(false);

            var mapped = new List<SupportRequestDto>(rows.Count);
            foreach (var row in rows.OrderByDescending(item => item.RequestedAtUtc))
            {
                var linked = await _sla.FindLinkedRightsAsync(row).ConfigureAwait(false);
                mapped.Add(SupportRequestMapper.ToDto(
                    row,
                    society?.TimeZoneId,
                    _sla.RightsSlaDays,
                    linked));
            }

            return mapped;
        }
    }
}
