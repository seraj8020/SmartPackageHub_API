using HubManagement.Application.Intake.Converters;
using HubManagement.Application.Intake.Helpers;
using HubManagement.Application.PackageHub.DTOs;
using HubManagement.Application.PackageHub.Services;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using Microsoft.Extensions.Logging;
using SmartPackageHub.Applications.Abstractions.Commands;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.PackageHub.Commands
{
    /// <summary>
    /// Resident unavailable at door: return package to hub on the previous intake slot
    /// when still free, or on another free intake slot when staff picks / system suggests one.
    /// </summary>
    public sealed class ReShelveAfterFailedDeliveryCommandHandler
        : CreateCommandHandler<ReShelveAfterFailedDeliveryCommand, PackageCommandResult>
    {
        private static readonly Action<ILogger, Guid, string, Exception?> LogReShelved =
            LoggerMessage.Define<Guid, string>(
                LogLevel.Information,
                new EventId(1, nameof(ReShelveAfterFailedDeliveryCommandHandler)),
                "Re-shelved package {PackageId} at {ShelfCode} after failed door delivery");

        private readonly IRepository<Package> _packages;
        private readonly IRepository<Shelf> _shelves;
        private readonly IRepository<PackageCustodyHop> _custodyHops;
        private readonly IRepository<User> _users;
        private readonly ILogger<ReShelveAfterFailedDeliveryCommandHandler> _logger;

        public ReShelveAfterFailedDeliveryCommandHandler(
            IRepository<Package> packages,
            IRepository<Shelf> shelves,
            IRepository<PackageCustodyHop> custodyHops,
            IRepository<User> users,
            ILogger<ReShelveAfterFailedDeliveryCommandHandler> logger,
            IUnitOfWork unitOfWork) : base(unitOfWork)
        {
            _packages = packages;
            _shelves = shelves;
            _custodyHops = custodyHops;
            _users = users;
            _logger = logger;
        }

        public override async Task<PackageCommandResult> Handle(
            ReShelveAfterFailedDeliveryCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);

            var package = await _packages.GetByIdAsync(request.PackageId).ConfigureAwait(false);
            if (package is null)
                return new PackageCommandResult(false, false, false, "Package not found.", null);

            if (!PackageStaffGuard.HasSocietyAccess(package, request.StaffSocietyIds))
            {
                return new PackageCommandResult(
                    true, false, false, "Staff is not assigned to this package's society.", null, Forbidden: true);
            }

            return await UnitOfWork!.ExecuteWithSocietyShelfLockAsync(
                    package.SocietyId,
                    ct => ReShelveUnderLockAsync(request, package, ct),
                    cancellationToken)
                .ConfigureAwait(false);
        }

        private async Task<PackageCommandResult> ReShelveUnderLockAsync(
            ReShelveAfterFailedDeliveryCommand request,
            Package package,
            CancellationToken cancellationToken)
        {
            await _packages.ReloadAsync(package, cancellationToken).ConfigureAwait(false);

            if (package.Status != PackageStatus.Dispatched)
            {
                return new PackageCommandResult(
                    true, true, false, "Only dispatched packages can be returned to the shelf after a failed delivery.", null);
            }

            var resolved = ResolveIntakeSlot(package, request.Request?.ShelfCode);
            if (resolved.Error is not null)
            {
                return new PackageCommandResult(
                    true, resolved.Conflict, false, resolved.Error, null);
            }

            var shelf = resolved.Shelf!;
            var previousCode = resolved.PreviousCode;

            try
            {
                if (package.ShelfId != shelf.Id)
                    package.AssignShelf(shelf.Id);
                package.ReShelveAfterFailedDelivery();
            }
            catch (InvalidOperationException ex)
            {
                return new PackageCommandResult(true, false, false, ex.Message, null);
            }

            await RecordReturnedCustodyAsync(package, shelf, previousCode, cancellationToken).ConfigureAwait(false);
            try
            {
                await UnitOfWork!.CommitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (ConcurrentUpdateException)
            {
                return new PackageCommandResult(
                    true, true, false, "Already updated by another operator.", null);
            }

            LogReShelved(_logger, package.Id, shelf.Code, null);

            var message = BuildMessage(shelf.Code, previousCode, resolved.WasSuggested);
            return new PackageCommandResult(true, false, true, message, null, ShelfCode: shelf.Code);
        }

        private (Shelf? Shelf, string? PreviousCode, bool WasSuggested, string? Error, bool Conflict) ResolveIntakeSlot(
            Package package,
            string? requestedShelfCode)
        {
            var societyShelves = _shelves.FetchMulti(s => s.SocietyId == package.SocietyId).ToList();
            var intakeShelves = societyShelves.Where(s => !s.IsReturnShelf).ToList();
            var occupancyPackages = _packages.FetchMulti(
                    p => p.SocietyId == package.SocietyId &&
                         p.Id != package.Id &&
                         p.ShelfId != null &&
                         (p.Status == PackageStatus.Shelved || p.Status == PackageStatus.ReturnShelved),
                    noTracking: true)
                .ToList();

            Shelf? previous = package.ShelfId is Guid previousId
                ? societyShelves.FirstOrDefault(s => s.Id == previousId)
                : null;
            var previousCode = previous?.Code;

            var requestedCode = IntakeText.Clean(requestedShelfCode, 50);
            Shelf? shelf = null;
            var wasSuggested = false;

            if (requestedCode is not null)
            {
                shelf = societyShelves.FirstOrDefault(s =>
                    string.Equals(s.Code, requestedCode, StringComparison.OrdinalIgnoreCase));
                if (shelf is null)
                    return (null, previousCode, false, $"Shelf slot '{requestedCode}' was not found.", false);
                if (shelf.IsReturnShelf)
                {
                    return (null, previousCode, false,
                        $"Slot {shelf.Code} is a return shelf. Use an intake shelf for this package.",
                        false);
                }
            }
            else if (previous is not null &&
                     !previous.IsReturnShelf &&
                     !ShelfOccupancy.IsFull(previous, occupancyPackages) &&
                     TowerAllows(previous, package))
            {
                shelf = previous;
            }
            else
            {
                wasSuggested = true;
                shelf = ShelfSuggester.Suggest(
                    intakeShelves,
                    occupancyPackages,
                    package.SocietyId,
                    package.IsColdStorage,
                    package.TowerWing,
                    forReturnShelf: false);
            }

            if (shelf is not null && !TowerAllows(shelf, package))
            {
                return (null, previousCode, false,
                    $"Slot {shelf.Code} belongs to tower {shelf.TowerOrWing}, not resident tower {package.TowerWing}.",
                    false);
            }

            if (shelf is not null && ShelfOccupancy.IsFull(shelf, occupancyPackages))
            {
                wasSuggested = true;
                shelf = ShelfSuggester.Suggest(
                    intakeShelves,
                    occupancyPackages,
                    package.SocietyId,
                    package.IsColdStorage,
                    package.TowerWing,
                    forReturnShelf: false);
            }

            if (shelf is null || ShelfOccupancy.IsFull(shelf, occupancyPackages))
            {
                return (null, previousCode, wasSuggested,
                    "No free intake shelf slots are available. Add slots or free an occupied slot.",
                    true);
            }

            return (shelf, previousCode, wasSuggested, null, false);
        }

        private static bool TowerAllows(Shelf shelf, Package package) =>
            shelf.IsColdStorage ||
            string.IsNullOrWhiteSpace(package.TowerWing) ||
            ResidentMatcher.TowerEquals(shelf.TowerOrWing, package.TowerWing);

        private async Task RecordReturnedCustodyAsync(
            Package package,
            Shelf shelf,
            string? previousCode,
            CancellationToken cancellationToken)
        {
            var fromZone = PackageCustodyRecorder.LatestZone(_custodyHops, package.Id)
                ?? PackageCustodyRecorder.DoorZone(package.TowerWing, package.FlatNumber.Value);
            var staffName = await PackageCustodyRecorder
                .ResolveUsernameAsync(_users, package.StaffUserId, cancellationToken)
                .ConfigureAwait(false);

            var notes = string.IsNullOrWhiteSpace(previousCode) ||
                        string.Equals(previousCode, shelf.Code, StringComparison.OrdinalIgnoreCase)
                ? "Resident unavailable — returned to hub shelf slot"
                : $"Resident unavailable — moved from {previousCode} to {shelf.Code}";

            PackageCustodyRecorder.Insert(
                _custodyHops,
                package.Id,
                package.SocietyId,
                PackageCustodyHopKinds.ReturnedToCage,
                DateTime.UtcNow,
                fromZone: fromZone,
                toZone: PackageCustodyRecorder.ResolveShelfZone(shelf),
                locationLabel: shelf.Code,
                staffUserId: package.StaffUserId,
                staffUsername: staffName,
                notes: notes);
        }

        private static string BuildMessage(string shelfCode, string? previousCode, bool wasSuggested)
        {
            if (wasSuggested &&
                !string.IsNullOrWhiteSpace(previousCode) &&
                !string.Equals(previousCode, shelfCode, StringComparison.OrdinalIgnoreCase))
            {
                return $"Previous slot {previousCode} was unavailable. Package returned to hub slot {shelfCode}.";
            }

            if (!string.IsNullOrWhiteSpace(previousCode) &&
                !string.Equals(previousCode, shelfCode, StringComparison.OrdinalIgnoreCase))
            {
                return $"Package returned to hub slot {shelfCode} (was {previousCode}).";
            }

            return $"Package returned to hub slot {shelfCode}.";
        }
    }
}
