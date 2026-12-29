using HubManagement.Application.PackageHub.DTOs;
using HubManagement.Application.PackageHub.Services;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using Microsoft.Extensions.Logging;
using SmartPackageHub.Applications.Abstractions.Commands;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.Scans.Commands
{
    public sealed class ScanHandoverCommandHandler : UpdateCommandHandler<ScanHandoverCommand, PackageCommandResult>
    {
        private static readonly Action<ILogger, Guid, string?, Exception?> LogScanHandover =
            LoggerMessage.Define<Guid, string?>(
                LogLevel.Information,
                new EventId(1, nameof(ScanHandoverCommandHandler)),
                "Handed over package {PackageId} to {Staff}");
        private readonly IRepository<Package> _packages;
        private readonly IRepository<Delivery> _deliveries;
        private readonly IRepository<PackageCustodyHop> _custodyHops;
        private readonly IRepository<User> _users;
        private readonly ILogger<ScanHandoverCommandHandler> _logger;

        public ScanHandoverCommandHandler(
            IRepository<Package> packages,
            IRepository<Delivery> deliveries,
            IRepository<PackageCustodyHop> custodyHops,
            IRepository<User> users,
            ILogger<ScanHandoverCommandHandler> logger,
            IUnitOfWork unitOfWork) : base(unitOfWork)
        {
            _packages = packages;
            _deliveries = deliveries;
            _custodyHops = custodyHops;
            _users = users;
            _logger = logger;
        }

        public override async Task<PackageCommandResult> Handle(ScanHandoverCommand request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var code = request.Request.Code?.Trim();
            if (string.IsNullOrWhiteSpace(code))
                return new PackageCommandResult(true, false, false, "Code is required", null);

            var packageId = Guid.TryParse(code, out var parsedId) ? parsedId : Guid.Empty;
            var package = _packages.FetchMulti(item =>
                    item.Id == packageId ||
                    item.PkgNumber == code ||
                    item.CourierAwb == code ||
                    item.SphTrackingNumber.Value == code)
                .FirstOrDefault();
            if (package == null)
                return new PackageCommandResult(false, false, false, "Package not found", null);
            if (package.Status == PackageStatus.Delivered)
                return new PackageCommandResult(true, false, false, "Package already handed over", null);
            if (package.ResidentId is not Guid residentId || residentId == Guid.Empty)
                return new PackageCommandResult(true, false, false, "Package is not assigned to a resident", null);

            package.MarkCollected();
            var utcNow = DateTime.UtcNow;
            var actor = request.StaffUserId != Guid.Empty ? request.StaffUserId : package.StaffUserId;
            var delivery = Delivery.Create(
                package.SocietyId,
                package.Id,
                actor,
                residentId,
                null,
                null,
                "Handover",
                utcNow,
                string.IsNullOrWhiteSpace(request.Request.Notes) ? "Handed over via scan" : request.Request.Notes.Trim());
            delivery.CompleteDelivery();
            _deliveries.Insert(delivery);

            var staffName = await PackageCustodyRecorder
                .ResolveUsernameAsync(_users, actor, cancellationToken)
                .ConfigureAwait(false);
            PackageCustodyRecorder.Insert(
                _custodyHops,
                package.Id,
                package.SocietyId,
                PackageCustodyHopKinds.Delivered,
                utcNow,
                fromZone: PackageCustodyRecorder.LatestZone(_custodyHops, package.Id),
                toZone: PackageCustodyRecorder.DoorZone(package.TowerWing, package.FlatNumber.Value),
                locationLabel: package.FlatNumber.Value,
                staffUserId: actor,
                staffUsername: staffName,
                notes: "Handover");

            await UnitOfWork!.CommitAsync(cancellationToken).ConfigureAwait(false);
            LogScanHandover(_logger, package.Id, actor.ToString(), null);
            return new PackageCommandResult(true, false, true, "Package handed over", PackageDetailsDto.From(package));
        }
    }
}
