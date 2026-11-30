using System.Globalization;
using System.Security.Cryptography;
using SmartPackageHub.Common.Services.FeatureFlags.Abstractions;
using HubManagement.Application.Intake.DTOs;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using Microsoft.Extensions.Logging;
using SmartPackageHub.Applications.Abstractions.Commands;
using SmartPackageHub.Applications.Abstractions.Repositories;
using HubManagement.Application.Intake.Converters;
using HubManagement.Application.Intake.Helpers;
using HubManagement.Application.Intake.Services;
using HubManagement.Application.DeliverySlots.Helpers;
using HubManagement.Application.DeliverySlots.Services;
using HubManagement.Application.PackageHub.DTOs;
using HubManagement.Application.PackageHub.Services;

namespace HubManagement.Application.PackageHub.Commands
{
    public sealed class AssignShelfCommandHandler : CreateCommandHandler<AssignShelfCommand, AssignShelfResult>
    {
        private static readonly TimeSpan PickupOtpLifetime = TimeSpan.FromDays(7);

        private static readonly Action<ILogger, string, Guid, Exception?> LogShelfAssigned =
            LoggerMessage.Define<string, Guid>(
                LogLevel.Information,
                new EventId(1, nameof(AssignShelfCommandHandler)),
                "Assigned shelf {ShelfCode} to package {PackageId}");

        private readonly IRepository<Package> _packages;
        private readonly IRepository<PackageIntake> _intakes;
        private readonly IRepository<Shelf> _shelves;
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<OtpLog> _otpLogs;
        private readonly IRepository<DeliverySlot> _deliverySlots;
        private readonly IRepository<SocietyDeliverySlotWindow> _slotWindows;
        private readonly IRepository<Notification> _notifications;
        private readonly IRepository<PackageImage> _images;
        private readonly IRepository<PackageCustodyHop> _custodyHops;
        private readonly IRepository<User> _users;
        private readonly IntakeNotificationChannel _queue;
        private readonly IFeatureFlags _featureFlags;
        private readonly ILogger<AssignShelfCommandHandler> _logger;

        public AssignShelfCommandHandler(
            IRepository<Package> packages,
            IRepository<PackageIntake> intakes,
            IRepository<Shelf> shelves,
            IRepository<Resident> residents,
            IRepository<OtpLog> otpLogs,
            IRepository<DeliverySlot> deliverySlots,
            IRepository<SocietyDeliverySlotWindow> slotWindows,
            IRepository<Notification> notifications,
            IRepository<PackageImage> images,
            IRepository<PackageCustodyHop> custodyHops,
            IRepository<User> users,
            IntakeNotificationChannel queue,
            IFeatureFlags featureFlags,
            ILogger<AssignShelfCommandHandler> logger,
            IUnitOfWork unitOfWork) : base(unitOfWork)
        {
            _packages = packages;
            _intakes = intakes;
            _shelves = shelves;
            _residents = residents;
            _otpLogs = otpLogs;
            _deliverySlots = deliverySlots;
            _slotWindows = slotWindows;
            _notifications = notifications;
            _images = images;
            _custodyHops = custodyHops;
            _users = users;
            _queue = queue;
            _featureFlags = featureFlags;
            _logger = logger;
        }

        public override async Task<AssignShelfResult> Handle(AssignShelfCommand request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);

            var package = await _packages.GetByIdAsync(request.PackageId).ConfigureAwait(false);
            if (package == null)
            {
                return new AssignShelfResult { Found = false, Message = "Package was not found." };
            }

            if (package.Status != PackageStatus.Received)
            {
                return new AssignShelfResult
                {
                    Found = true,
                    Conflict = true,
                    Succeeded = false,
                    Message = $"Only received packages can be shelved (current status: {package.Status}).",
                };
            }

            // When CashOnDelivery feature is off, skip COD approval gates so staff can still shelf.
            if (_featureFlags.CashOnDelivery)
            {
                if (package.IsCod && package.CodApprovalStatus == CodApprovalStatus.Pending)
                {
                    return new AssignShelfResult
                    {
                        Found = true,
                        Succeeded = false,
                        Message = "COD package is waiting for resident approval before it can be shelved.",
                    };
                }

                if (package.IsCod && package.CodApprovalStatus == CodApprovalStatus.Rejected)
                {
                    return new AssignShelfResult
                    {
                        Found = true,
                        Succeeded = false,
                        Message = "COD was rejected by the resident. Package cannot be shelved.",
                    };
                }

                if (package.IsCod && package.CodApprovalStatus != CodApprovalStatus.Approved)
                {
                    return new AssignShelfResult
                    {
                        Found = true,
                        Succeeded = false,
                        Message = "COD package must be approved before shelving.",
                    };
                }
            }

            var requestedCode = IntakeText.Clean(request.ShelfCode, 50);
            var societyShelves = _shelves.FetchMulti(shelf => shelf.SocietyId == package.SocietyId).ToList();
            var shelf = requestedCode == null ? null : societyShelves.FirstOrDefault(item =>
                string.Equals(item.Code, requestedCode, StringComparison.OrdinalIgnoreCase));
            var wasSuggested = shelf == null;

            // Ambient shelves must match the resident tower; cold shelves are society-shared.
            if (shelf != null &&
                !shelf.IsColdStorage &&
                !string.IsNullOrWhiteSpace(package.TowerWing) &&
                !ResidentMatcher.TowerEquals(shelf.TowerOrWing, package.TowerWing))
            {
                return new AssignShelfResult
                {
                    Found = true,
                    Succeeded = false,
                    Message = $"Shelf {shelf.Code} belongs to tower {shelf.TowerOrWing}, not resident tower {package.TowerWing}.",
                };
            }

            var societyPackages = _packages.FetchMulti(item => item.SocietyId == package.SocietyId).ToList();

            if (shelf != null && ShelfOccupancy.IsFull(shelf, societyPackages))
            {
                // Requested A-12-3 (or rack) is occupied/reserved — fall back to next free slot.
                wasSuggested = true;
                shelf = ShelfSuggester.Suggest(
                    societyShelves,
                    societyPackages,
                    package.SocietyId,
                    request.IsColdStorage || package.IsColdStorage,
                    package.TowerWing);
            }

            if (shelf == null)
            {
                shelf = ShelfSuggester.Suggest(
                    societyShelves,
                    societyPackages,
                    package.SocietyId,
                    request.IsColdStorage || package.IsColdStorage,
                    package.TowerWing);
            }

            if (shelf != null && ShelfOccupancy.IsFull(shelf, societyPackages))
            {
                return new AssignShelfResult
                {
                    Found = true,
                    Conflict = true,
                    Succeeded = false,
                    Message = "No free shelf slots are available. Add slots (e.g. A-12-3) or free a reserved slot.",
                };
            }

            if (shelf != null)
            {
                package.AssignShelf(shelf.Id);
                package.ShelfPackage();
                await RecordShelvedCustodyAsync(package, shelf, cancellationToken).ConfigureAwait(false);
            }

            var (otp, resident) = await IssuePickupOtpIfNeededAsync(package, shelf).ConfigureAwait(false);

            await UnitOfWork!.CommitAsync(cancellationToken).ConfigureAwait(false);

            var intake = _intakes.FetchMulti(row => row.PackageId == package.Id).FirstOrDefault();
            if (intake != null)
                _queue.Enqueue(intake.Id);

            if (shelf != null)
                LogShelfAssigned(_logger, shelf.Code, package.Id, null);

            return new AssignShelfResult
            {
                Found = true,
                Succeeded = true,
                Message = BuildAssignShelfMessage(shelf, wasSuggested),
                Receipt = await MapReceiptAsync(intake, package, shelf?.Code ?? string.Empty, otp, resident).ConfigureAwait(false),
            };
        }

        private async Task RecordShelvedCustodyAsync(Package package, Shelf shelf, CancellationToken cancellationToken)
        {
            var staffName = await PackageCustodyRecorder
                .ResolveUsernameAsync(_users, package.StaffUserId, cancellationToken)
                .ConfigureAwait(false);
            PackageCustodyRecorder.RecordShelved(
                _custodyHops,
                package,
                shelf.Code,
                PackageCustodyRecorder.ResolveShelfZone(shelf),
                package.StaffUserId,
                staffName);
        }

        private async Task<(string? Otp, Resident? Resident)> IssuePickupOtpIfNeededAsync(Package package, Shelf? shelf)
        {
            if (shelf is null || package.ResidentId is not Guid residentId)
                return (null, null);

            var resident = await _residents.GetByIdAsync(residentId).ConfigureAwait(false);
            if (resident is null)
                return (null, null);

            var otp = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
            _otpLogs.Insert(OtpLog.Generate(resident.SocietyId, resident.Id, package.Id, otp, PickupOtpLifetime, "Pickup"));
            AssignDefaultDeliverySlot(package, resident);
            return (otp, resident);
        }

        private void AssignDefaultDeliverySlot(Package package, Resident resident)
        {
            var activeByPackage = _deliverySlots
                .FetchMulti(slot =>
                    slot.PackageId == package.Id &&
                    slot.Status != DeliverySlotWindows.StatusCancelled)
                .GroupBy(slot => slot.PackageId)
                .ToDictionary(group => group.Key, group => group.First());

            var configured = SocietyDeliverySlotWindowCatalog.GetActiveWindows(_slotWindows, package.SocietyId);
            var defaultWindow = DeliverySlotWindows.RequireDefault(configured);

            DefaultDeliverySlotService.EnsureDefaultForPackage(
                _deliverySlots,
                package,
                resident.Id,
                DateTime.UtcNow,
                activeByPackage,
                defaultWindow);
        }

        private Task<ConfirmIntakeResponse> MapReceiptAsync(
            PackageIntake? intake,
            Package package,
            string shelfCode,
            string? otp,
            Resident? resident)
        {
            ResidentMatchDto? residentDto = resident != null ? ResidentMatcher.ToDto(resident) : null;
            var notified = _notifications.GetAll().Any(notification =>
                notification.PackageId == package.Id && notification.Content.TemplateName == "IntakeReceived");

            return Task.FromResult(new ConfirmIntakeResponse
            {
                IntakeId = intake?.Id ?? Guid.Empty,
                PackageId = package.Id,
                PkgNumber = package.PkgNumber,
                Awb = package.CourierAwb,
                Courier = package.CourierPartner,
                ShelfCode = shelfCode,
                Status = package.Status.ToString(),
                IsCod = package.IsCod,
                CodAmount = package.CodAmount,
                CodApprovalStatus = package.CodApprovalStatus.ToString(),
                PickupOtp = otp,
                PickupQrPayload = string.IsNullOrEmpty(otp) ? string.Empty : $"SPH|{package.PkgNumber}|{otp}",
                NotificationStatus = notified ? "Dispatched" : "Queued",
                MatchStatus = intake?.MatchStatus ?? "missing",
                PhotoStored = intake != null && _images
                    .FetchMulti(image => image.IntakeId == intake.Id, noTracking: true)
                    .Any(),
                Resident = residentDto,
            });
        }

        private static string BuildAssignShelfMessage(Shelf? shelf, bool wasSuggested)
        {
            if (shelf == null)
                return "No shelf slot is configured for this resident's tower. Package remains received and slot is unassigned.";
            if (wasSuggested)
                return $"Requested slot was unavailable. Package shelved at {shelf.Code}. Resident can collect from {shelf.Code}.";
            return $"Package shelved at {shelf.Code}. Resident can collect from {shelf.Code}.";
        }
    }
}
