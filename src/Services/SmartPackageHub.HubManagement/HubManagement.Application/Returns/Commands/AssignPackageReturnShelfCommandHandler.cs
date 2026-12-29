using HubManagement.Application.Intake.Converters;
using HubManagement.Application.Intake.Helpers;
using HubManagement.Application.PackageHub.Services;
using HubManagement.Application.Returns.DTOs;
using HubManagement.Application.Returns.Services;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using Microsoft.Extensions.Logging;
using SmartPackageHub.Applications.Abstractions.Commands;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Returns.Commands
{
    public sealed class AssignPackageReturnShelfCommandHandler
        : UpdateCommandHandler<AssignPackageReturnShelfCommand, PackageReturnCommandResult>
    {
        private static readonly Action<ILogger, string, Guid, Exception?> LogShelved =
            LoggerMessage.Define<string, Guid>(
                LogLevel.Information,
                new EventId(1, nameof(AssignPackageReturnShelfCommandHandler)),
                "Assigned return shelf {ShelfCode} to return {ReturnId}");

        private readonly IRepository<PackageReturn> _returns;
        private readonly IRepository<PackageReturnImage> _images;
        private readonly IRepository<Package> _packages;
        private readonly IRepository<Shelf> _shelves;
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<AuditLog> _auditLogs;
        private readonly ILogger<AssignPackageReturnShelfCommandHandler> _logger;

        public AssignPackageReturnShelfCommandHandler(
            IRepository<PackageReturn> returns,
            IRepository<PackageReturnImage> images,
            IRepository<Package> packages,
            IRepository<Shelf> shelves,
            IRepository<Resident> residents,
            IRepository<AuditLog> auditLogs,
            ILogger<AssignPackageReturnShelfCommandHandler> logger,
            IUnitOfWork unitOfWork) : base(unitOfWork)
        {
            _returns = returns;
            _images = images;
            _packages = packages;
            _shelves = shelves;
            _residents = residents;
            _auditLogs = auditLogs;
            _logger = logger;
        }

        public override async Task<PackageReturnCommandResult> Handle(
            AssignPackageReturnShelfCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);

            if (request.StaffUserId == Guid.Empty)
                return PackageReturnCommandResult.Fail("Staff user id is required.");

            var packageReturn = await _returns.GetByIdAsync(request.ReturnId).ConfigureAwait(false);
            if (packageReturn is null)
                return PackageReturnCommandResult.NotFound("Return was not found.");

            var societyDenied = PackageReturnStaffGuard.EnsureSocietyAccess(
                packageReturn,
                request.StaffSocietyIds);
            if (societyDenied is not null)
                return societyDenied;

            return await UnitOfWork!.ExecuteWithSocietyShelfLockAsync(
                    packageReturn.SocietyId,
                    ct => AssignReturnUnderLockAsync(request, packageReturn, ct),
                    cancellationToken)
                .ConfigureAwait(false);
        }

        private async Task<PackageReturnCommandResult> AssignReturnUnderLockAsync(
            AssignPackageReturnShelfCommand request,
            PackageReturn packageReturn,
            CancellationToken cancellationToken)
        {
            await _returns.ReloadAsync(packageReturn, cancellationToken).ConfigureAwait(false);

            var staffUserId = request.StaffUserId;

            if (packageReturn.Status is not (PackageReturnStatus.ReturnReceived or PackageReturnStatus.ReturnShelved))
                return PackageReturnCommandResult.Fail(
                    $"Return must be received before assigning a shelf (current: {packageReturn.Status}).",
                    conflict: true);

            var package = await _packages.GetByIdAsync(packageReturn.PackageId).ConfigureAwait(false);
            if (package is null)
                return PackageReturnCommandResult.NotFound("Package was not found.");

            await _packages.ReloadAsync(package, cancellationToken).ConfigureAwait(false);

            var resolved = ResolveReturnSlot(package, packageReturn.SocietyId, request.Request?.ShelfCode);
            if (resolved.Error is not null)
                return PackageReturnCommandResult.Fail(resolved.Error, conflict: resolved.Conflict);

            var shelf = resolved.Shelf!;

            try
            {
                packageReturn.AssignReturnShelf(shelf.Id);
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
            {
                return PackageReturnCommandResult.Fail(ex.Message, conflict: ex is InvalidOperationException);
            }

            package.AssignShelf(shelf.Id);
            package.SyncReturnStatus(PackageReturnStatus.ReturnShelved);

            _auditLogs.Insert(AuditLog.Create(
                packageReturn.SocietyId,
                staffUserId,
                nameof(PackageReturn),
                packageReturn.Id,
                "ReturnShelved",
                DateTime.UtcNow,
                $"{{\"shelfCode\":\"{shelf.Code}\",\"packageId\":\"{package.Id}\",\"reason\":\"{packageReturn.Reason}\"}}"));

            try
            {
                await UnitOfWork!.CommitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (ConcurrentUpdateException)
            {
                return PackageReturnCommandResult.Fail(
                    "Already shelved by another operator.",
                    conflict: true);
            }

            LogShelved(_logger, shelf.Code, packageReturn.Id, null);

            var resident = await _residents.GetByIdAsync(packageReturn.ResidentId).ConfigureAwait(false);
            var photos = _images.FetchMulti(i => i.ReturnId == packageReturn.Id, noTracking: true).ToList();
            var message = resolved.WasSuggested
                ? $"Requested return slot was unavailable. Return shelved at {shelf.Code}."
                : $"Return shelved at {shelf.Code}.";

            return PackageReturnCommandResult.Ok(
                PackageReturnMapper.ToDto(packageReturn, photos, package, resident, shelf.Code),
                message);
        }

        private (Shelf? Shelf, bool WasSuggested, string? Error, bool Conflict) ResolveReturnSlot(
            Package package,
            Guid societyId,
            string? requestedShelfCode)
        {
            var requestedCode = IntakeText.Clean(requestedShelfCode, 50);
            var societyShelves = _shelves.FetchMulti(s => s.SocietyId == societyId).ToList();
            var returnShelves = societyShelves.Where(s => s.IsReturnShelf).ToList();
            var shelf = requestedCode is null
                ? null
                : societyShelves.FirstOrDefault(s =>
                    string.Equals(s.Code, requestedCode, StringComparison.OrdinalIgnoreCase));
            var wasSuggested = shelf is null;

            if (shelf is not null && !shelf.IsReturnShelf)
            {
                return (null, false,
                    $"Slot {shelf.Code} is an intake shelf. Assign a dedicated return shelf instead.",
                    false);
            }

            if (shelf is not null &&
                !shelf.IsColdStorage &&
                !string.IsNullOrWhiteSpace(package.TowerWing) &&
                !ResidentMatcher.TowerEquals(shelf.TowerOrWing, package.TowerWing))
            {
                return (null, false,
                    $"Slot {shelf.Code} belongs to tower {shelf.TowerOrWing}, not resident tower {package.TowerWing}.",
                    false);
            }

            var societyPackages = _packages.FetchMulti(
                    p => p.SocietyId == package.SocietyId &&
                         p.ShelfId != null &&
                         (p.Status == PackageStatus.Shelved || p.Status == PackageStatus.ReturnShelved),
                    noTracking: true)
                .ToList();

            if (shelf is not null && ShelfOccupancy.IsFull(shelf, societyPackages))
            {
                wasSuggested = true;
                shelf = ShelfSuggester.Suggest(
                    returnShelves,
                    societyPackages,
                    package.SocietyId,
                    package.IsColdStorage,
                    package.TowerWing,
                    forReturnShelf: true);
            }

            shelf ??= ShelfSuggester.Suggest(
                returnShelves,
                societyPackages,
                package.SocietyId,
                package.IsColdStorage,
                package.TowerWing,
                forReturnShelf: true);

            if (shelf is not null && ShelfOccupancy.IsFull(shelf, societyPackages))
            {
                return (null, wasSuggested,
                    "No free return shelf slots are available. Add return slots (same coding as intake) or free a reserved slot.",
                    true);
            }

            if (shelf is null)
            {
                return (null, wasSuggested,
                    "No return shelf is configured for this resident's tower. Add return racks in Admin → Shelves (purpose: Return).",
                    false);
            }

            return (shelf, wasSuggested, null, false);
        }
    }
}
