using AutoMapper;
using HubManagement.Application.PackageHub.Services;
using HubManagement.Application.Societies.DTOs;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using SmartPackageHub.Applications.Abstractions.Queries;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Societies.Queries
{
    public sealed class GetShelfInventoryQueryHandler : QueryHandler<GetShelfInventoryQuery, List<ShelfInventoryDto>?>
    {
        private readonly IRepository<Society> _societies;
        private readonly IRepository<Shelf> _shelves;
        private readonly IRepository<Package> _packages;

        public GetShelfInventoryQueryHandler(
            IMapper mapper,
            IRepository<Society> societies,
            IRepository<Shelf> shelves,
            IRepository<Package> packages) : base(mapper)
        {
            _societies = societies;
            _shelves = shelves;
            _packages = packages;
        }

        protected override async Task<List<ShelfInventoryDto>?> HandleAsync(GetShelfInventoryQuery request)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (await _societies.GetByIdAsync(request.SocietyId).ConfigureAwait(false) is null)
                return null;

            // Filter in SQL, not after materializing history.
            // Run sequentially: one scoped DbContext cannot run concurrent queries (EF throws).
            var shelves = await _shelves.ListAsync(
                    shelf => shelf.SocietyId == request.SocietyId,
                    noTracking: true)
                .ConfigureAwait(false);

            var includeDispatched = request.IncludeDispatchedReserved;
            var packages = await _packages.ListAsync(
                    package =>
                        package.SocietyId == request.SocietyId &&
                        package.ShelfId != null &&
                        (package.Status == PackageStatus.Shelved ||
                         package.Status == PackageStatus.ReturnShelved ||
                         (includeDispatched && package.Status == PackageStatus.Dispatched)),
                    noTracking: true)
                .ConfigureAwait(false);

            var packagesByShelf = packages
                .Where(package =>
                    package.ShelfId.HasValue &&
                    (ShelfOccupancy.OccupiesSlot(package) ||
                     (includeDispatched && package.Status == PackageStatus.Dispatched)))
                .GroupBy(package => package.ShelfId!.Value)
                .ToDictionary(
                    group => group.Key,
                    group => group.OrderByDescending(package => package.RecievedAt).ToList());

            return shelves
                .OrderBy(shelf => shelf.Code, StringComparer.OrdinalIgnoreCase)
                .Select(shelf =>
                {
                    var stored = packagesByShelf.GetValueOrDefault(shelf.Id) ?? [];
                    // Staff capacity: only true occupancy. Admin reserved view: include Dispatched in count.
                    var capacityCount = includeDispatched
                        ? stored.Count
                        : stored.Count(ShelfOccupancy.OccupiesSlot);
                    return new ShelfInventoryDto
                    {
                        Id = shelf.Id,
                        Code = shelf.Code,
                        TowerOrWing = shelf.TowerOrWing ?? string.Empty,
                        Zone = shelf.Location?.Zone ?? string.Empty,
                        Capacity = shelf.Capacity,
                        PackageCount = capacityCount,
                        IsFull = shelf.Capacity > 0 && capacityCount >= shelf.Capacity,
                        IsColdStorage = shelf.IsColdStorage,
                        IsReturnShelf = shelf.IsReturnShelf,
                        Packages = stored.Select(package => new ShelfInventoryPackageDto
                        {
                            Id = package.Id,
                            ResidentName = package.RecipientName,
                            PackageNumber = package.PkgNumber,
                            Courier = package.CourierPartner,
                            ReceivedAt = package.RecievedAt,
                            Status = package.Status.ToString(),
                        }).ToList(),
                    };
                })
                .ToList();
        }
    }
}
