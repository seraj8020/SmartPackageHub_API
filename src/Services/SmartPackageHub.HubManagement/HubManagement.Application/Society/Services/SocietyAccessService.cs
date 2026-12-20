using HubManagement.Core.Hubs.Entities;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Societies.Services
{
    public sealed class SocietyAccessService
    {
        public const string BlockedMessage =
            "This society is offboarded. Resident and staff access is blocked during cool-off and after wipe.";

        private readonly IRepository<Society> _societies;
        private readonly IRepository<Resident> _residents;

        public SocietyAccessService(IRepository<Society> societies, IRepository<Resident> residents)
        {
            _societies = societies;
            _residents = residents;
        }

        public bool IsAccessBlocked(Guid societyId)
        {
            if (societyId == Guid.Empty)
                return false;

            var society = _societies.GetAll(noTracking: true).FirstOrDefault(item => item.Id == societyId);
            return society?.IsAccessBlocked == true;
        }

        public IReadOnlyList<Guid> FilterLiveSocietyIds(IEnumerable<Guid> societyIds)
        {
            var ids = societyIds.Distinct().ToList();
            if (ids.Count == 0)
                return ids;

            var blocked = _societies.GetAll(noTracking: true)
                .Where(item => ids.Contains(item.Id) && (item.OffboardedAtUtc != null || item.WipedAtUtc != null))
                .Select(item => item.Id)
                .ToHashSet();

            return ids.Where(id => !blocked.Contains(id)).ToList();
        }

        public bool IsResidentSocietyBlocked(Guid residentId)
        {
            var resident = _residents.GetAll(noTracking: true).FirstOrDefault(item => item.Id == residentId);
            return resident is not null && IsAccessBlocked(resident.SocietyId);
        }
    }
}
