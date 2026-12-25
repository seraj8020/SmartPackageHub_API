using AutoMapper;
using HubManagement.Application.DeliverySlots;
using HubManagement.Application.DeliverySlots.Helpers;
using HubManagement.Application.DeliverySlots.Services;
using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using Microsoft.Extensions.Logging;
using SmartPackageHub.Applications.Abstractions.Queries;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed class GetResidentPackagesQueryHandler : QueryHandler<GetResidentPackagesQuery, List<ResidentPackageDto>?>
    {
        private static readonly Action<ILogger, int, Exception?> LogArrivalPhotoFlagsFailed =
            LoggerMessage.Define<int>(
                LogLevel.Warning,
                new EventId(1, nameof(GetResidentPackagesQueryHandler)),
                "Could not resolve arrival-photo flags for {PackageCount} inbox packages; returning packages without HasArrivalPhoto.");

        private readonly IRepository<Resident> _residents;
        private readonly IRepository<Package> _packages;
        private readonly IRepository<DeliverySlot> _slots;
        private readonly IRepository<SocietyDeliverySlotWindow> _slotWindows;
        private readonly IRepository<PackageIntake> _intakes;
        private readonly IRepository<PackageImage> _images;
        private readonly IRepository<Shelf> _shelves;
        private readonly IRepository<AuthorizedCollector> _collectors;
        private readonly IRepository<Society> _societies;
        private readonly ILogger<GetResidentPackagesQueryHandler> _logger;

        public GetResidentPackagesQueryHandler(
            IMapper mapper,
            IRepository<Resident> residents,
            IRepository<Package> packages,
            IRepository<DeliverySlot> slots,
            IRepository<SocietyDeliverySlotWindow> slotWindows,
            IRepository<PackageIntake> intakes,
            IRepository<PackageImage> images,
            IRepository<Shelf> shelves,
            IRepository<AuthorizedCollector> collectors,
            IRepository<Society> societies,
            ILogger<GetResidentPackagesQueryHandler> logger) : base(mapper)
        {
            _residents = residents;
            _packages = packages;
            _slots = slots;
            _slotWindows = slotWindows;
            _intakes = intakes;
            _images = images;
            _shelves = shelves;
            _collectors = collectors;
            _societies = societies;
            _logger = logger;
        }

        protected override async Task<List<ResidentPackageDto>?> HandleAsync(GetResidentPackagesQuery request)
        {
            ArgumentNullException.ThrowIfNull(request);
            var resident = await _residents.GetByIdAsync(request.ResidentId).ConfigureAwait(false);
            if (resident == null)
                return null;

            // Inbox = shelved (+ dispatched). Also include pending COD so the resident can approve/reject.
            var waiting = await _packages.ListAsync(
                p =>
                    p.ResidentId == resident.Id &&
                    (
                        p.Status == PackageStatus.Shelved ||
                        p.Status == PackageStatus.Dispatched ||
                        (p.IsCod &&
                         p.CodApprovalStatus == CodApprovalStatus.Pending &&
                         p.Status == PackageStatus.Received)
                    ),
                cancellationToken: default,
                noTracking: true).ConfigureAwait(false);

            if (waiting.Count == 0)
                return [];

            var packageIds = waiting.Select(p => p.Id).ToHashSet();
            var slotRows = await _slots.ListAsync(
                slot =>
                    slot.ResidentId == resident.Id &&
                    slot.Status != DeliverySlotWindows.StatusCancelled,
                cancellationToken: default,
                noTracking: true).ConfigureAwait(false);

            var activeSlots = slotRows
                .Where(slot => packageIds.Contains(slot.PackageId))
                .GroupBy(slot => slot.PackageId)
                .ToDictionary(
                    group => group.Key,
                    group => group
                        .OrderByDescending(slot => slot.CreatedAtUtc)
                        .ThenByDescending(slot => slot.WindowStart)
                        .First());

            // Bool-only damage flag — never load note/photo bytes on the inbox list.
            var damagedByPackage = (await _intakes.ListAsync(
                    intake => packageIds.Contains(intake.PackageId) && intake.IsDamaged,
                    cancellationToken: default,
                    noTracking: true).ConfigureAwait(false))
                .Select(intake => intake.PackageId)
                .ToHashSet();

            // Arrival-photo flag must never take down the inbox (photo store / EF edge cases).
            var arrivalPhotoPackageIds = await ResolveArrivalPhotoPackageIdsSafeAsync(packageIds)
                .ConfigureAwait(false);

            var shelfIds = waiting
                .Where(p => p.ShelfId.HasValue)
                .Select(p => p.ShelfId!.Value)
                .Distinct()
                .ToHashSet();
            var shelvesById = shelfIds.Count == 0
                ? new Dictionary<Guid, Shelf>()
                : (await _shelves.ListAsync(
                        shelf => shelfIds.Contains(shelf.Id),
                        cancellationToken: default,
                        noTracking: true).ConfigureAwait(false))
                    .ToDictionary(shelf => shelf.Id);

            var now = DateTime.UtcNow;
            var society = await _societies.GetByIdAsync(resident.SocietyId).ConfigureAwait(false);
            var overdueAfterHours = society?.OverdueAfterHours ?? ResidentPackageOverdue.DefaultOverdueAfterHours;
            var collectorRows = await _collectors.ListAsync(
                    row => packageIds.Contains(row.PackageId) && row.IsActive,
                    cancellationToken: default,
                    noTracking: true).ConfigureAwait(false);
            var collectorsByPackage = collectorRows
                .Where(row => row.IsValidAt(now))
                .GroupBy(row => row.PackageId)
                .ToDictionary(
                    group => group.Key,
                    group => group.OrderByDescending(row => row.AuthorizedAtUtc).First());

            var configuredWindows = SocietyDeliverySlotWindowCatalog.GetActiveWindows(
                _slotWindows,
                resident.SocietyId);

            return waiting
                .OrderByDescending(p => p.RecievedAt)
                .Select(p =>
                {
                    activeSlots.TryGetValue(p.Id, out var slot);
                    Shelf? shelf = null;
                    if (p.ShelfId.HasValue)
                        shelvesById.TryGetValue(p.ShelfId.Value, out shelf);
                    collectorsByPackage.TryGetValue(p.Id, out var collector);

                    return MapInboxPackage(
                        p,
                        slot,
                        shelf,
                        collector,
                        damagedByPackage.Contains(p.Id),
                        arrivalPhotoPackageIds.Contains(p.Id),
                        configuredWindows,
                        overdueAfterHours,
                        now);
                }).ToList();
        }

        private static ResidentPackageDto MapInboxPackage(
            Package p,
            DeliverySlot? slot,
            Shelf? shelf,
            AuthorizedCollector? collector,
            bool isDamaged,
            bool hasArrivalPhoto,
            IReadOnlyList<DeliverySlotWindowDefinition> configuredWindows,
            int overdueAfterHours,
            DateTime now)
        {
            var overdue = ResidentPackageOverdue.Evaluate(
                p.Status,
                p.RecievedAt,
                p.ShelfAssignedAtUtc,
                overdueAfterHours,
                now);

            return new ResidentPackageDto
            {
                Id = p.Id,
                TrackingNumber = p.SphTrackingNumber.Value,
                CourierAwb = string.IsNullOrWhiteSpace(p.CourierAwb) ? null : p.CourierAwb.Trim(),
                ReceivedAt = p.RecievedAt,
                ShelfAssignedAtUtc = p.ShelfAssignedAtUtc,
                Courier = p.CourierPartner,
                Category = p.Category,
                Weight = p.Dimensions.Weight,
                Length = p.Dimensions.Length,
                Width = p.Dimensions.Width,
                Height = p.Dimensions.Height,
                FlatNumber = p.FlatNumber.Value,
                PkgNumber = p.PkgNumber,
                Status = p.Status.ToString(),
                IsCod = p.IsCod,
                CodAmount = p.CodAmount,
                CodApprovalStatus = p.CodApprovalStatus.ToString(),
                DeliverySlotStatus = slot?.Status,
                DeliverySlotWindowStart = slot?.WindowStart,
                DeliverySlotWindowEnd = slot?.WindowEnd,
                DeliverySlotLabel = slot == null
                    ? null
                    : DeliverySlotWindows.LabelFor(configuredWindows, slot.WindowStart, slot.WindowEnd),
                PreferredDeliveryMethod = p.PreferredDeliveryMethod,
                IsDamaged = isDamaged,
                HasArrivalPhoto = hasArrivalPhoto,
                AuthorizedCollectorName = collector?.CollectorName,
                AuthorizedCollectorPhone = collector?.CollectorPhone,
                ShelfCode = shelf?.Code,
                ShelfTowerOrWing = shelf?.TowerOrWing,
                ShelfZone = shelf?.Location?.Zone,
                ShelfAisle = shelf?.Location?.Aisle,
                ShelfTier = shelf?.Location is null ? null : shelf.Location.Tier,
                IsColdStorage = shelf?.IsColdStorage == true || p.IsColdStorage,
                IsOverdue = overdue.IsOverdue,
                HeldHours = overdue.HeldHours,
                OverdueDays = overdue.OverdueDays,
            };
        }

        private async Task<HashSet<Guid>> ResolveArrivalPhotoPackageIdsSafeAsync(HashSet<Guid> packageIds)
        {
            if (packageIds.Count == 0)
                return [];

            try
            {
                // EF-safe predicate only; Kind / empty StorageKey filtered in memory.
                var rows = await _images.ListAsync(
                        image => packageIds.Contains(image.PackageId),
                        cancellationToken: default,
                        noTracking: true)
                    .ConfigureAwait(false);
                return ResidentArrivalPhotoLookup.PackageIdsWithArrivalPhoto(rows, packageIds);
            }
#pragma warning disable CA1031 // Inbox must still return packages if photo flag lookup fails.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogArrivalPhotoFlagsFailed(_logger, packageIds.Count, ex);
                return [];
            }
        }
    }
}
