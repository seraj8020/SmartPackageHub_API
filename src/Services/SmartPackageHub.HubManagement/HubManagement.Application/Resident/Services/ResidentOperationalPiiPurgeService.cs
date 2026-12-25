using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using Microsoft.Extensions.Logging;
using SmartPackageHub.Applications.Abstractions.Repositories;
using SmartPackageHub.Common.Services.Storage.Abstractions;

namespace HubManagement.Application.HubResidents.Services
{
    /// <summary>
    /// After approved resident erase: remove operational PII. Audit rows keep ids and timestamps only.
    /// In-flight parcels keep tower/flat/AWB until handover or return close, then anonymise.
    /// </summary>
    public sealed class ResidentOperationalPiiPurgeService
    {
        private static readonly Action<ILogger, string, Guid, Exception?> LogBlobDeleteFailed =
            LoggerMessage.Define<string, Guid>(
                LogLevel.Warning,
                new EventId(1, nameof(ResidentOperationalPiiPurgeService)),
                "Failed deleting erase blob {StorageKey} for package {PackageId}");

        private readonly IRepository<Package> _packages;
        private readonly IRepository<PackageIntake> _intakes;
        private readonly IRepository<Delivery> _deliveries;
        private readonly IRepository<PackageDeliveryEvidence> _evidence;
        private readonly IRepository<PackageImage> _images;
        private readonly IRepository<PackageReturn> _returns;
        private readonly IRepository<PackageReturnImage> _returnImages;
        private readonly IRepository<PackageCustodyHop> _hops;
        private readonly IRepository<DeliverySlot> _slots;
        private readonly IRepository<OtpLog> _otpLogs;
        private readonly IRepository<Notification> _notifications;
        private readonly IRepository<AuthorizedCollector> _collectors;
        private readonly IRepository<SupportRequest> _support;
        private readonly IRepository<GuestAccess> _guests;
        private readonly IRepository<VacationHold> _holds;
        private readonly IRepository<Resident> _residents;
        private readonly IParcelPhotoStore _photos;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ILogger<ResidentOperationalPiiPurgeService> _logger;

        public ResidentOperationalPiiPurgeService(
            IRepository<Package> packages,
            IRepository<PackageIntake> intakes,
            IRepository<Delivery> deliveries,
            IRepository<PackageDeliveryEvidence> evidence,
            IRepository<PackageImage> images,
            IRepository<PackageReturn> returns,
            IRepository<PackageReturnImage> returnImages,
            IRepository<PackageCustodyHop> hops,
            IRepository<DeliverySlot> slots,
            IRepository<OtpLog> otpLogs,
            IRepository<Notification> notifications,
            IRepository<AuthorizedCollector> collectors,
            IRepository<SupportRequest> support,
            IRepository<GuestAccess> guests,
            IRepository<VacationHold> holds,
            IRepository<Resident> residents,
            IParcelPhotoStore photos,
            IUnitOfWork unitOfWork,
            ILogger<ResidentOperationalPiiPurgeService> logger)
        {
            _packages = packages;
            _intakes = intakes;
            _deliveries = deliveries;
            _evidence = evidence;
            _images = images;
            _returns = returns;
            _returnImages = returnImages;
            _hops = hops;
            _slots = slots;
            _otpLogs = otpLogs;
            _notifications = notifications;
            _collectors = collectors;
            _support = support;
            _guests = guests;
            _holds = holds;
            _residents = residents;
            _photos = photos;
            _unitOfWork = unitOfWork;
            _logger = logger;
        }

        public async Task<ResidentPiiPurgeCounts> PurgeResidentAsync(
            Guid residentId,
            CancellationToken cancellationToken,
            bool forceFullAnonymise = false)
        {
            var packages = _packages.FetchMulti(p => p.ResidentId == residentId).ToList();
            var counts = new ResidentPiiPurgeCounts();

            foreach (var package in packages)
            {
                await DeleteBlobsForPackageAsync(package.Id, cancellationToken).ConfigureAwait(false);
                if (forceFullAnonymise || package.IsTerminalForErasure)
                {
                    AnonymisePackageGraph(package, DateTime.UtcNow);
                    counts.PackagesAnonymised++;
                }
                else
                {
                    RedactInFlightPackage(package);
                    counts.PackagesRedactedInFlight++;
                }
            }

            foreach (var row in _support.FetchMulti(s => s.ResidentId == residentId))
            {
                row.ScrubForErasure();
                _support.Update(row);
                counts.SupportTicketsScrubbed++;
            }

            foreach (var guest in _guests.FetchMulti(g => g.ResidentId == residentId))
            {
                guest.ScrubForErasure();
                _guests.Update(guest);
            }

            foreach (var collector in _collectors.FetchMulti(c => c.ResidentId == residentId))
            {
                collector.ScrubForErasure();
                _collectors.Update(collector);
            }

            _notifications.Remove(_notifications.FetchMulti(n => n.ResidentId == residentId).ToList());
            foreach (var hold in _holds.FetchMulti(h => h.ResidentId == residentId && h.IsActive))
            {
                hold.Cancel();
                _holds.Update(hold);
            }

            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
            return counts;
        }

        public async Task PurgePackageIfResidentErasedAsync(Guid packageId, CancellationToken cancellationToken)
        {
            var package = await _packages.GetByIdAsync(packageId).ConfigureAwait(false);
            if (package?.ResidentId is not Guid residentId)
                return;

            var resident = await _residents.GetByIdAsync(residentId).ConfigureAwait(false);
            if (resident is null || resident.IsActive)
                return;

            await DeleteBlobsForPackageAsync(package.Id, cancellationToken).ConfigureAwait(false);
            if (package.IsTerminalForErasure)
                AnonymisePackageGraph(package, DateTime.UtcNow);
            else
                RedactInFlightPackage(package);

            await _unitOfWork.CommitAsync(cancellationToken).ConfigureAwait(false);
        }

        private void RedactInFlightPackage(Package package)
        {
            package.RedactRecipientNameForErasure();
            _packages.Update(package);

            foreach (var intake in _intakes.FetchMulti(i => i.PackageId == package.Id))
            {
                intake.ClearSensitiveData();
                _intakes.Update(intake);
            }

            foreach (var image in _images.FetchMulti(i => i.PackageId == package.Id))
            {
                image.ScrubForRetention();
                _images.Update(image);
            }
        }

        private void AnonymisePackageGraph(Package package, DateTime purgedAtUtc)
        {
            package.AnonymiseForRetention(purgedAtUtc);
            _packages.Update(package);

            foreach (var intake in _intakes.FetchMulti(i => i.PackageId == package.Id))
            {
                intake.ClearSensitiveData();
                _intakes.Update(intake);
            }

            foreach (var delivery in _deliveries.FetchMulti(d => d.PackageId == package.Id))
            {
                delivery.ScrubForRetention();
                _deliveries.Update(delivery);
            }

            foreach (var row in _evidence.FetchMulti(e => e.PackageId == package.Id))
            {
                row.ScrubForRetention();
                _evidence.Update(row);
            }

            foreach (var image in _images.FetchMulti(i => i.PackageId == package.Id))
            {
                image.ScrubForRetention();
                _images.Update(image);
            }

            foreach (var hop in _hops.FetchMulti(h => h.PackageId == package.Id))
            {
                hop.ScrubForRetention();
                _hops.Update(hop);
            }

            var returns = _returns.FetchMulti(r => r.PackageId == package.Id).ToList();
            foreach (var ret in returns)
            {
                ret.ScrubForRetention();
                _returns.Update(ret);
                foreach (var image in _returnImages.FetchMulti(i => i.ReturnId == ret.Id))
                {
                    image.ScrubForRetention();
                    _returnImages.Update(image);
                }
            }

            _otpLogs.Remove(_otpLogs.FetchMulti(o => o.PackageId == package.Id).ToList());
            _notifications.Remove(_notifications.FetchMulti(n => n.PackageId == package.Id).ToList());
            _collectors.Remove(_collectors.FetchMulti(c => c.PackageId == package.Id).ToList());
            _slots.Remove(_slots.FetchMulti(s => s.PackageId == package.Id).ToList());
        }

        private async Task DeleteBlobsForPackageAsync(Guid packageId, CancellationToken cancellationToken)
        {
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var key in _images
                         .FetchMulti(i => i.PackageId == packageId, noTracking: true)
                         .Where(i => !string.IsNullOrWhiteSpace(i.StorageKey) && i.StorageKey != "purged")
                         .Select(i => i.StorageKey))
            {
                keys.Add(key);
            }

            foreach (var key in _evidence
                         .FetchMulti(e => e.PackageId == packageId, noTracking: true)
                         .Where(e => !string.IsNullOrWhiteSpace(e.StorageKey))
                         .Select(e => e.StorageKey))
            {
                keys.Add(key);
            }

            var returnIds = _returns
                .FetchMulti(r => r.PackageId == packageId, noTracking: true)
                .Select(r => r.Id)
                .ToList();
            if (returnIds.Count > 0)
            {
                foreach (var key in _returnImages
                             .FetchMulti(i => returnIds.Contains(i.ReturnId), noTracking: true)
                             .Where(i => !string.IsNullOrWhiteSpace(i.StorageKey))
                             .Select(i => i.StorageKey))
                {
                    keys.Add(key);
                }
            }

            var intake = _intakes.FetchMulti(i => i.PackageId == packageId, noTracking: true).FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(intake?.DamageImagePath))
                keys.Add(intake.DamageImagePath);

            foreach (var key in keys)
            {
                try
                {
                    await _photos.DeleteAsync(key, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogBlobDeleteFailed(_logger, key, packageId, ex);
                }
            }
        }
    }
}
