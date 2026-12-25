using AutoMapper;
using HubManagement.Application.Analytics.Services;
using HubManagement.Application.DeliverySlots;
using HubManagement.Application.DeliverySlots.DTOs;
using HubManagement.Application.DeliverySlots.Helpers;
using HubManagement.Application.DeliverySlots.Services;
using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using SmartPackageHub.Applications.Abstractions.Queries;
using SmartPackageHub.Applications.Abstractions.Repositories;
using SmartPackageHub.Common.Services.Storage.Abstractions;

namespace HubManagement.Application.HubResidents.Queries
{
    public sealed class GetResidentPackageDetailQueryHandler
        : QueryHandler<GetResidentPackageDetailQuery, ResidentPackageDetailDto?>
    {
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<Package> _packages;
        private readonly IRepository<DeliverySlot> _slots;
        private readonly IRepository<SocietyDeliverySlotWindow> _slotWindows;
        private readonly IRepository<PackageIntake> _intakes;
        private readonly IRepository<PackageReturn> _returns;
        private readonly IRepository<PackageReturnImage> _returnImages;
        private readonly IRepository<Shelf> _shelves;
        private readonly IRepository<PackageImage> _images;
        private readonly IRepository<AuthorizedCollector> _collectors;
        private readonly IParcelPhotoStore _photos;
        private readonly SensitiveAuditWriter _audit;
        private readonly IRepository<Society> _societies;

        public GetResidentPackageDetailQueryHandler(
            IMapper mapper,
            IRepository<Resident> residents,
            IRepository<Package> packages,
            IRepository<DeliverySlot> slots,
            IRepository<SocietyDeliverySlotWindow> slotWindows,
            IRepository<PackageIntake> intakes,
            IRepository<PackageReturn> returns,
            IRepository<PackageReturnImage> returnImages,
            IRepository<Shelf> shelves,
            IRepository<PackageImage> images,
            IRepository<AuthorizedCollector> collectors,
            IParcelPhotoStore photos,
            SensitiveAuditWriter audit,
            IRepository<Society> societies) : base(mapper)
        {
            _residents = residents;
            _packages = packages;
            _slots = slots;
            _slotWindows = slotWindows;
            _intakes = intakes;
            _returns = returns;
            _returnImages = returnImages;
            _shelves = shelves;
            _images = images;
            _collectors = collectors;
            _photos = photos;
            _audit = audit;
            _societies = societies;
        }

        protected override async Task<ResidentPackageDetailDto?> HandleAsync(GetResidentPackageDetailQuery request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var resident = await _residents.GetByIdAsync(request.ResidentId).ConfigureAwait(false);
            if (resident is null)
                return null;

            var package = await _packages.GetByIdAsync(request.PackageId).ConfigureAwait(false);
            if (package is null || package.ResidentId != resident.Id)
                return null;

            var (slot, scheduleHistory, configuredWindows) = await LoadScheduleAsync(package, resident)
                .ConfigureAwait(false);
            var intake = await LoadLatestIntakeAsync(package.Id).ConfigureAwait(false);
            var arrivalPhoto = await TryResolveArrivalPhotoAsync(resident.Id, package.Id).ConfigureAwait(false);
            var (isDamaged, hubNote) = await ResolveDamageAsync(resident.Id, package.Id, intake)
                .ConfigureAwait(false);
            if (arrivalPhoto?.ArrivalPhotoUrl is not null)
            {
                _audit.Stage(
                    package.SocietyId,
                    resident.UserId,
                    nameof(Package),
                    package.Id,
                    SensitiveAuditActions.PhotoSignedUrlIssued,
                    new { kind = "arrival", source = "package-detail", signed = arrivalPhoto.ArrivalPhotoExpiresAtUtc is not null });
            }

            if (hubNote?.DamagePhotoUrl is not null)
            {
                _audit.Stage(
                    package.SocietyId,
                    resident.UserId,
                    nameof(Package),
                    package.Id,
                    SensitiveAuditActions.PhotoSignedUrlIssued,
                    new { kind = "damage", source = "package-detail", signed = hubNote.DamagePhotoExpiresAtUtc is not null });
            }

            if (arrivalPhoto?.ArrivalPhotoUrl is not null || hubNote?.DamagePhotoUrl is not null)
                await _audit.WriteAsync(
                    package.SocietyId,
                    resident.UserId,
                    nameof(Package),
                    package.Id,
                    SensitiveAuditActions.PhotoViewed,
                    new { source = "package-detail" },
                    CancellationToken.None).ConfigureAwait(false);
            var yourReturn = await ResolveReturnAsync(resident.Id, package.Id).ConfigureAwait(false);

            Shelf? shelf = null;
            if (package.ShelfId.HasValue)
                shelf = await _shelves.GetByIdAsync(package.ShelfId.Value).ConfigureAwait(false);

            var collector = await PackageHoldLookup
                .FindActiveCollectorAsync(_collectors, package.Id, DateTime.UtcNow)
                .ConfigureAwait(false);

            var society = await _societies.GetByIdAsync(package.SocietyId).ConfigureAwait(false);
            var overdueAfterHours = society?.OverdueAfterHours ?? ResidentPackageOverdue.DefaultOverdueAfterHours;

            return MapDetail(
                package,
                slot,
                configuredWindows,
                scheduleHistory,
                isDamaged,
                arrivalPhoto,
                hubNote,
                yourReturn,
                shelf,
                collector,
                overdueAfterHours);
        }

        private async Task<(
            DeliverySlot? Slot,
            IReadOnlyList<DeliveryScheduleHistoryItemDto> History,
            IReadOnlyList<DeliverySlotWindowDefinition> Windows)> LoadScheduleAsync(
            Package package,
            Resident resident)
        {
            var allSlotRows = await _slots.ListAsync(
                    slot =>
                        slot.PackageId == package.Id &&
                        slot.ResidentId == resident.Id,
                    cancellationToken: default,
                    noTracking: true).ConfigureAwait(false);
            var configuredWindows = SocietyDeliverySlotWindowCatalog.GetActiveWindows(
                _slotWindows,
                resident.SocietyId);
            var slot = allSlotRows
                .Where(row => !string.Equals(
                    row.Status,
                    DeliverySlotWindows.StatusCancelled,
                    StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(row => row.CreatedAtUtc)
                .ThenByDescending(row => row.WindowStart)
                .FirstOrDefault();
            var scheduleHistory = DeliveryScheduleHistoryMapper.Map(allSlotRows, configuredWindows);
            return (slot, scheduleHistory, configuredWindows);
        }

        private async Task<PackageIntake?> LoadLatestIntakeAsync(Guid packageId)
        {
            return (await _intakes.ListAsync(
                    intake => intake.PackageId == packageId,
                    cancellationToken: default,
                    noTracking: true).ConfigureAwait(false))
                .OrderByDescending(intake => intake.ScannedAt)
                .FirstOrDefault();
        }

        private async Task<HubArrivalPhotoDto?> TryResolveArrivalPhotoAsync(Guid residentId, Guid packageId)
        {
            try
            {
                var arrivalImage = ResidentArrivalPhotoLookup.FindForPackage(_images, packageId);
                if (arrivalImage is null)
                    return null;

                var (arrivalUrl, arrivalExpires) = await ResidentArrivalPhotoUrls.ResolveAsync(
                        _photos,
                        residentId,
                        packageId,
                        arrivalImage.StorageKey).ConfigureAwait(false);
                return new HubArrivalPhotoDto
                {
                    ArrivalPhotoUrl = arrivalUrl,
                    ArrivalPhotoExpiresAtUtc = arrivalExpires,
                };
            }
#pragma warning disable CA1031 // Detail payload must still return when photo URL resolution fails.
            catch
#pragma warning restore CA1031
            {
                return null;
            }
        }

        private async Task<(bool IsDamaged, HubIntakeDamageNoteDto? HubNote)> ResolveDamageAsync(
            Guid residentId,
            Guid packageId,
            PackageIntake? intake)
        {
            var isDamaged = intake?.IsDamaged == true;
            if (!isDamaged || intake is null)
                return (isDamaged, null);

            var (url, expires) = await ResidentDamagePhotoUrls.ResolveAsync(
                    _photos,
                    residentId,
                    packageId,
                    intake.DamageImagePath).ConfigureAwait(false);

            return (true, new HubIntakeDamageNoteDto
            {
                DamageNote = intake.DamageNote,
                DamagePhotoUrl = url,
                DamagePhotoExpiresAtUtc = expires,
            });
        }

        private async Task<ResidentReturnRequestDto?> ResolveReturnAsync(Guid residentId, Guid packageId)
        {
            var packageReturn = ResidentReturnRequestBuilder.FindForPackage(_returns, packageId, residentId);
            if (packageReturn is null)
                return null;

            var returnPhotos = _returnImages
                .FetchMulti(image => image.ReturnId == packageReturn.Id, noTracking: true)
                .ToList();
            return await ResidentReturnRequestBuilder.ToDtoAsync(
                    packageReturn,
                    returnPhotos,
                    _photos,
                    residentId)
                .ConfigureAwait(false);
        }

        private static ResidentPackageDetailDto MapDetail(
            Package package,
            DeliverySlot? slot,
            IReadOnlyList<DeliverySlotWindowDefinition> configuredWindows,
            IReadOnlyList<DeliveryScheduleHistoryItemDto> scheduleHistory,
            bool isDamaged,
            HubArrivalPhotoDto? arrivalPhoto,
            HubIntakeDamageNoteDto? hubNote,
            ResidentReturnRequestDto? yourReturn,
            Shelf? shelf,
            AuthorizedCollector? collector,
            int overdueAfterHours)
        {
            var overdue = ResidentPackageOverdue.Evaluate(
                package.Status,
                package.RecievedAt,
                package.ShelfAssignedAtUtc,
                overdueAfterHours,
                DateTime.UtcNow);

            return new()
            {
                Id = package.Id,
                TrackingNumber = package.SphTrackingNumber.Value,
                ReceivedAt = package.RecievedAt,
                ShelfAssignedAtUtc = package.ShelfAssignedAtUtc,
                Courier = package.CourierPartner,
                Category = package.Category,
                Weight = package.Dimensions.Weight,
                FlatNumber = package.FlatNumber.Value,
                PkgNumber = package.PkgNumber,
                Status = package.Status.ToString(),
                IsCod = package.IsCod,
                CodAmount = package.CodAmount,
                CodApprovalStatus = package.CodApprovalStatus.ToString(),
                DeliverySlotStatus = slot?.Status,
                DeliverySlotWindowStart = slot?.WindowStart,
                DeliverySlotWindowEnd = slot?.WindowEnd,
                DeliverySlotLabel = slot == null
                    ? null
                    : DeliverySlotWindows.LabelFor(
                        configuredWindows,
                        slot.WindowStart,
                        slot.WindowEnd),
                PreferredDeliveryMethod = package.PreferredDeliveryMethod,
                DeliveryScheduleHistory = scheduleHistory,
                IsDamaged = isDamaged,
                AuthorizedCollector = collector is null
                    ? null
                    : GetPackageAuthorizedCollectorQueryHandler.MapCollector(collector),
                ShelfCode = shelf?.Code,
                ShelfTowerOrWing = shelf?.TowerOrWing,
                ShelfZone = shelf?.Location?.Zone,
                ShelfAisle = shelf?.Location?.Aisle,
                ShelfTier = shelf?.Location is null ? null : shelf.Location.Tier,
                IsColdStorage = shelf?.IsColdStorage == true || package.IsColdStorage,
                IsOverdue = overdue.IsOverdue,
                HeldHours = overdue.HeldHours,
                OverdueDays = overdue.OverdueDays,
                HubArrivalPhoto = arrivalPhoto,
                HubIntakeNote = hubNote,
                YourReturnRequest = yourReturn,
            };
        }
    }
}
