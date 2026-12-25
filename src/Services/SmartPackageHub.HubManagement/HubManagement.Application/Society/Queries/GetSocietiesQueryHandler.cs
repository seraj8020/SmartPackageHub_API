using AutoMapper;
using HubManagement.Application.Societies.DTOs;
using HubManagement.Application.Societies.Services;
using HubManagement.Core.Hubs.Entities;
using SmartPackageHub.Applications.Abstractions.Queries;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Societies.Queries
{
    public sealed class GetSocietiesQueryHandler : QueryHandler<GetSocietiesQuery, List<SocietyDetailsDto>>
    {
        private readonly IRepository<Society> _societies;
        private readonly SocietiesListCache _cache;

        public GetSocietiesQueryHandler(
            IMapper mapper,
            IRepository<Society> societies,
            SocietiesListCache cache) : base(mapper)
        {
            _societies = societies;
            _cache = cache;
        }

        protected override async Task<List<SocietyDetailsDto>> HandleAsync(GetSocietiesQuery request)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (_cache.TryGet(out var cached))
                return cached.ToList();

            // Read-only list: no tracking, one query, project after materializing society rows only.
            var rows = await _societies.ListAsync(noTracking: true).ConfigureAwait(false);
            var societies = rows
                .OrderBy(society => society.Name, StringComparer.OrdinalIgnoreCase)
                .Select(SocietyDetailsDto.From)
                .ToList();

            _cache.Set(societies);
            return societies;
        }
    }
}
