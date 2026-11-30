using AutoMapper;
using HubManagement.Application.DeliverySlots;
using HubManagement.Application.DeliverySlots.Helpers;
using HubManagement.Application.DeliverySlots.Services;
using HubManagement.Application.HubResidents.DTOs;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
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
            IParcelPhotoStore photos) : base(mapper)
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
                .Where(row => row.Status != DeliverySlotWindows.StatusCancelled)
                .OrderByDescending(row => row.CreatedAtUtc)
                .ThenByDescending(row => row.WindowStart)
                .FirstOrDefault();
            var scheduleHistory = DeliveryScheduleHistoryMapper.Map(allSlotRows, configuredWindows);

            var intake = (await _intakes.ListAsync(
                    i => i.PackageId == package.Id,
                    cancellationToken: default,
                    noTracking: true).ConfigureAwait(false))
                .OrderByDescending(i => i.ScannedAt)
                .FirstOrDefault();

            HubArrivalPhotoDto? arrivalPhoto = null;
            try
            {
                var arrivalImage = ResidentArrivalPhotoLookup.FindForPackage(_images, package.Id);
                if (arrivalImage is not null)
                {
                    var (arrivalUrl, arrivalExpires) = await ResidentArrivalPhotoUrls.ResolveAsync(
                            _photos,
                            resident.Id,
                            package.Id,
                            arrivalImage.StorageKey).ConfigureAwait(false);
                    arrivalPhoto = new HubArrivalPhotoDto
                    {
                        ArrivalPhotoUrl = arrivalUrl,
                        ArrivalPhotoExpiresAtUtc = arrivalExpires,
                    };
                }
            }
#pragma warning disable CA1031 // Detail payload must still return when photo URL resolution fails.
            catch
#pragma warning restore CA1031
            {
                arrivalPhoto = null;
            }

            HubIntakeDamageNoteDto? hubNote = null;
            var isDamaged = intake?.IsDamaged == true;
            if (isDamaged && intake is not null)
            {
                var (url, expires) = await ResidentDamagePhotoUrls.ResolveAsync(
                        _photos,
                        resident.Id,
                        package.Id,
                        intake.DamageImagePath).ConfigureAwait(false);

                hubNote = new HubIntakeDamageNoteDto
                {
                    DamageNote = intake.DamageNote,
                    DamagePhotoUrl = url,
                    DamagePhotoExpiresAtUtc = expires,
                };
            }

            ResidentReturnRequestDto? yourReturn = null;
            var packageReturn = ResidentReturnRequestBuilder.FindForPackage(
                _returns,
                package.Id,
                resident.Id);
            if (packageReturn is not null)
            {
                var returnPhotos = _returnImages
                    .FetchMulti(i => i.ReturnId == packageReturn.Id, noTracking: true)
                    .ToList();
                yourReturn = await ResidentReturnRequestBuilder.ToDtoAsync(
                        packageReturn,
                        returnPhotos,
                        _photos,
                        resident.Id)
                    .ConfigureAwait(false);
            }

            Shelf? shelf = null;
            if (package.ShelfId.HasValue)
                shelf = await _shelves.GetByIdAsync(package.ShelfId.Value).ConfigureAwait(false);

            var now = DateTime.UtcNow;
            var collector = await PackageHoldLookup.FindActiveCollectorAsync(_collectors, package.Id, now)
                .ConfigureAwait(false);

            return new ResidentPackageDetailDto
            {
                Id = package.Id,
                TrackingNumber = package.SphTrackingNumber.Value,
                ReceivedAt = package.RecievedAt,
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
                HubArrivalPhoto = arrivalPhoto,
                HubIntakeNote = hubNote,
                YourReturnRequest = yourReturn,
            };
        }
    }
}
