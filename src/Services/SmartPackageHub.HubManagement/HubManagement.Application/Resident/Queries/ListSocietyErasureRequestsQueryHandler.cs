using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using MediatR;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed class ListSocietyErasureRequestsQueryHandler
        : IRequestHandler<ListSocietyErasureRequestsQuery, ErasureListResult>
    {
        private readonly IRepository<DataSubjectErasureRequest> _requests;
        private readonly IRepository<Resident> _residents;

        public ListSocietyErasureRequestsQueryHandler(
            IRepository<DataSubjectErasureRequest> requests,
            IRepository<Resident> residents)
        {
            _requests = requests;
            _residents = residents;
        }

        public Task<ErasureListResult> Handle(
            ListSocietyErasureRequestsQuery request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);

            var isPlatform = string.Equals(
                request.ActorRole,
                "PlatformAdmin",
                StringComparison.OrdinalIgnoreCase);
            var isAdmin = string.Equals(request.ActorRole, "Admin", StringComparison.OrdinalIgnoreCase);
            if (!isPlatform && !isAdmin)
            {
                return Task.FromResult(new ErasureListResult(
                    false,
                    "Admin access required.",
                    Array.Empty<DataSubjectErasureRequestDto>(),
                    Forbidden: true));
            }

            if (!isPlatform && !request.ActorSocietyIds.Contains(request.SocietyId))
            {
                return Task.FromResult(new ErasureListResult(
                    false,
                    "Society is not linked to this admin account.",
                    Array.Empty<DataSubjectErasureRequestDto>(),
                    Forbidden: true));
            }

            // Split filter branches so EF never sees string.Equals(..., StringComparison) (not translatable).
            var statusFilter = request.Status?.Trim();
            var rows = string.IsNullOrWhiteSpace(statusFilter)
                ? _requests.FetchMulti(
                        row => row.SocietyId == request.SocietyId,
                        noTracking: true)
                    .ToList()
                : _requests.FetchMulti(
                        row => row.SocietyId == request.SocietyId && row.Status == statusFilter,
                        noTracking: true)
                    .ToList();

            var residentIds = rows.Select(row => row.ResidentId).Distinct().ToList();
            var residents = residentIds.Count == 0
                ? new List<Resident>()
                : _residents.FetchMulti(row => residentIds.Contains(row.Id), noTracking: true).ToList();
            var byId = residents.ToDictionary(row => row.Id);

            var items = rows
                .OrderByDescending(row => row.RequestedAtUtc)
                .Select(row =>
                {
                    byId.TryGetValue(row.ResidentId, out var resident);
                    return ResidentSoftEraseService.ToDto(row, resident: resident);
                })
                .ToList();

            return Task.FromResult(new ErasureListResult(true, "OK", items));
        }
    }
}
