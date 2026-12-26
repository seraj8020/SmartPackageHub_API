using AutoMapper;
using HubManagement.Application.Intake.DTOs;
using HubManagement.Core.Hubs.Entities;
using SmartPackageHub.Applications.Abstractions.Queries;
using SmartPackageHub.Applications.Abstractions.Repositories;
using HubManagement.Application.Intake.Converters;

namespace HubManagement.Application.Intake.Queries
{
    public sealed class SearchResidentsQueryHandler : QueryHandler<SearchResidentsQuery, List<ResidentMatchDto>>
    {
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<VacationHold>? _vacationHolds;

        public SearchResidentsQueryHandler(
            IMapper mapper,
            IRepository<Resident> residents,
            IRepository<VacationHold>? vacationHolds = null) : base(mapper)
        {
            _residents = residents;
            _vacationHolds = vacationHolds;
        }

        protected override async Task<List<ResidentMatchDto>> HandleAsync(SearchResidentsQuery request)
        {
            ArgumentNullException.ThrowIfNull(request);
            var residents = _residents.GetAll().AsEnumerable();
            if (request.SocietyId is Guid societyId && societyId != Guid.Empty)
                residents = residents.Where(resident => resident.SocietyId == societyId);

            var matches = ResidentMatcher.Search(residents.ToList(), request.Query)
                .Select(ResidentMatcher.ToDto)
                .ToList();

            await ResidentMatchVacationEnricher
                .AttachActiveHoldsAsync(matches, _vacationHolds, DateTime.UtcNow)
                .ConfigureAwait(false);
            return matches;
        }
    }
}
