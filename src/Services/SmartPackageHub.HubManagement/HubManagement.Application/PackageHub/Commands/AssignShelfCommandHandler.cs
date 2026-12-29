using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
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
using HubManagement.Application.Analytics.Services;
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
        private readonly IRepository<ShelfAssignIdempotency> _idempotency;
        private readonly IntakeNotificationChannel _queue;
        private readonly IFeatureFlags _featureFlags;
        private readonly ILogger<AssignShelfCommandHandler> _logger;
        private readonly SensitiveAuditWriter _audit;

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
            IRepository<ShelfAssignIdempotency> idempotency,
            IntakeNotificationChannel queue,
            IFeatureFlags featureFlags,
            ILogger<AssignShelfCommandHandler> logger,
            SensitiveAuditWriter audit,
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
            _idempotency = idempotency;
            _queue = queue;
            _featureFlags = featureFlags;
            _logger = logger;
            _audit = audit;
        }

        public override async Task<AssignShelfResult> Handle(AssignShelfCommand request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);

            var package = await _packages.GetByIdAsync(request.PackageId).ConfigureAwait(false);
            if (package == null)
            {
                return new AssignShelfResult { Found = false, Message = "Package was not found." };
            }

            var keyError = ValidateIdempotencyKey(request.IdempotencyKey);
            if (keyError is not null)
                return keyError;

            var replay = await TryReplayAsync(request).ConfigureAwait(false);
            if (replay is not null)
                return replay;

            return await UnitOfWork!.ExecuteWithSocietyShelfLockAsync(
                    package.SocietyId,
                    ct => AssignUnderLockAsync(request, package, ct),
                    cancellationToken)
                .ConfigureAwait(false);
        }

        private async Task<AssignShelfResult> AssignUnderLockAsync(
            AssignShelfCommand request,
            Package package,
            CancellationToken cancellationToken)
        {
            var replay = await TryReplayAsync(request).ConfigureAwait(false);
            if (replay is not null)
                return replay;

            await _packages.ReloadAsync(package, cancellationToken).ConfigureAwait(false);

            if (package.Status != PackageStatus.Received)
            {
                return new AssignShelfResult
                {
                    Found = true,
                    Conflict = true,
                    Succeeded = false,
                    Message = package.Status == PackageStatus.Shelved
                        ? "Already shelved by another operator."
                        : $"Only received packages can be shelved (current status: {package.Status}).",
                };
            }

            var codBlocked = ValidateCodReadyToShelf(package);
            if (codBlocked is not null)
                return codBlocked;

            var resolved = ResolveIntakeSlot(package, request.ShelfCode, request.IsColdStorage);
            if (resolved.Error is not null)
            {
                return new AssignShelfResult
                {
                    Found = true,
                    Conflict = resolved.Conflict,
                    Succeeded = false,
                    Message = resolved.Error,
                };
            }

            var shelf = resolved.Shelf;
            var wasSuggested = resolved.WasSuggested;

            if (shelf != null)
            {
                package.AssignShelf(shelf.Id);
                package.ShelfPackage();
                await RecordShelvedCustodyAsync(package, shelf, cancellationToken).ConfigureAwait(false);
            }

            var (otp, resident) = await IssuePickupOtpIfNeededAsync(package, shelf).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(otp) && resident is not null)
            {
                _audit.Stage(
                    package.SocietyId,
                    package.StaffUserId,
                    nameof(Package),
                    package.Id,
                    SensitiveAuditActions.PickupOtpGenerated,
                    new { purpose = "Pickup", regenerated = false, source = "shelf", residentId = resident.Id });
            }

            var intake = _intakes.FetchMulti(row => row.PackageId == package.Id).FirstOrDefault();
            var receipt = await MapReceiptAsync(intake, package, shelf?.Code ?? string.Empty, otp, resident)
                .ConfigureAwait(false);
            RememberIdempotency(request, receipt);

            try
            {
                await UnitOfWork!.CommitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (ConcurrentUpdateException)
            {
                return new AssignShelfResult
                {
                    Found = true,
                    Conflict = true,
                    Succeeded = false,
                    Message = "Already shelved by another operator.",
                };
            }

            if (intake != null)
                _queue.Enqueue(intake.Id);

            if (shelf != null)
                LogShelfAssigned(_logger, shelf.Code, package.Id, null);

            return new AssignShelfResult
            {
                Found = true,
                Succeeded = true,
                Message = BuildAssignShelfMessage(shelf, wasSuggested),
                Receipt = receipt,
            };
        }

        private AssignShelfResult? ValidateCodReadyToShelf(Package package)
        {
            // When CashOnDelivery feature is off, skip COD approval gates so staff can still shelf.
            if (!_featureFlags.CashOnDelivery || !package.IsCod)
                return null;

            if (package.CodApprovalStatus == CodApprovalStatus.Pending)
            {
                return new AssignShelfResult
                {
                    Found = true,
                    Succeeded = false,
                    Message = "COD package is waiting for resident approval before it can be shelved.",
                };
            }

            if (package.CodApprovalStatus == CodApprovalStatus.Rejected)
            {
                return new AssignShelfResult
                {
                    Found = true,
                    Succeeded = false,
                    Message = "COD was rejected by the resident. Package cannot be shelved.",
                };
            }

            if (package.CodApprovalStatus != CodApprovalStatus.Approved)
            {
                return new AssignShelfResult
                {
                    Found = true,
                    Succeeded = false,
                    Message = "COD package must be approved before shelving.",
                };
            }

            return null;
        }

        private (Shelf? Shelf, bool WasSuggested, string? Error, bool Conflict) ResolveIntakeSlot(
            Package package,
            string? requestedShelfCode,
            bool requestIsColdStorage)
        {
            var requestedCode = IntakeText.Clean(requestedShelfCode, 50);
            var societyShelves = _shelves.FetchMulti(shelf => shelf.SocietyId == package.SocietyId).ToList();
            var shelf = requestedCode == null ? null : societyShelves.FirstOrDefault(item =>
                string.Equals(item.Code, requestedCode, StringComparison.OrdinalIgnoreCase));
            var wasSuggested = shelf == null;

            if (shelf != null && shelf.IsReturnShelf)
            {
                return (null, false,
                    $"Shelf {shelf.Code} is a return shelf. Use an intake shelf for inbound packages.",
                    false);
            }

            // Ambient shelves must match the resident tower; cold shelves are society-shared.
            if (shelf != null &&
                !shelf.IsColdStorage &&
                !string.IsNullOrWhiteSpace(package.TowerWing) &&
                !ResidentMatcher.TowerEquals(shelf.TowerOrWing, package.TowerWing))
            {
                return (null, false,
                    $"Shelf {shelf.Code} belongs to tower {shelf.TowerOrWing}, not resident tower {package.TowerWing}.",
                    false);
            }

            var societyPackages = LoadOccupyingPackages(package.SocietyId);
            var wantsCold = requestIsColdStorage || package.IsColdStorage;

            if (shelf != null && ShelfOccupancy.IsFull(shelf, societyPackages))
            {
                // Requested A-12-3 (or rack) is occupied/reserved — fall back to next free slot.
                wasSuggested = true;
                shelf = ShelfSuggester.Suggest(
                    societyShelves,
                    societyPackages,
                    package.SocietyId,
                    wantsCold,
                    package.TowerWing,
                    forReturnShelf: false);
            }

            shelf ??= ShelfSuggester.Suggest(
                societyShelves,
                societyPackages,
                package.SocietyId,
                wantsCold,
                package.TowerWing,
                forReturnShelf: false);

            if (shelf != null && ShelfOccupancy.IsFull(shelf, societyPackages))
            {
                return (null, wasSuggested,
                    "No free shelf slots are available. Add slots (e.g. A-12-3) or free a reserved slot.",
                    true);
            }

            return (shelf, wasSuggested, null, false);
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

        private List<Package> LoadOccupyingPackages(Guid societyId) =>
            _packages.FetchMulti(
                    item => item.SocietyId == societyId &&
                            item.ShelfId != null &&
                            (item.Status == PackageStatus.Shelved || item.Status == PackageStatus.ReturnShelved),
                    noTracking: true)
                .ToList();

        private static AssignShelfResult? ValidateIdempotencyKey(string? idempotencyKey)
        {
            if (string.IsNullOrWhiteSpace(idempotencyKey))
                return null;
            if (idempotencyKey.Trim().Length <= 128)
                return null;

            return new AssignShelfResult
            {
                Found = true,
                Succeeded = false,
                Message = "Idempotency-Key must be 128 characters or fewer.",
            };
        }

        private async Task<AssignShelfResult?> TryReplayAsync(AssignShelfCommand request)
        {
            if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
                return null;

            var key = request.IdempotencyKey.Trim();
            var stored = await _idempotency.FirstOrDefaultAsync(row => row.Key == key).ConfigureAwait(false);
            if (stored is null)
                return null;

            if (stored.PackageId != request.PackageId)
            {
                return new AssignShelfResult
                {
                    Found = true,
                    Conflict = true,
                    Succeeded = false,
                    Message = "Idempotency-Key was already used for a different package.",
                };
            }

            var receipt = JsonSerializer.Deserialize<ConfirmIntakeResponse>(stored.ResponseJson, IdempotencyJson);
            if (receipt is null)
            {
                return new AssignShelfResult
                {
                    Found = true,
                    Conflict = true,
                    Succeeded = false,
                    Message = "The previous shelf assignment could not be replayed.",
                };
            }

            return new AssignShelfResult
            {
                Found = true,
                Succeeded = true,
                Message = "Package shelved.",
                Receipt = receipt,
            };
        }

        private void RememberIdempotency(AssignShelfCommand request, ConfirmIntakeResponse receipt)
        {
            if (string.IsNullOrWhiteSpace(request.IdempotencyKey))
                return;

            _idempotency.Insert(ShelfAssignIdempotency.Create(
                request.IdempotencyKey.Trim(),
                request.PackageId,
                JsonSerializer.Serialize(receipt, IdempotencyJson),
                DateTime.UtcNow));
        }

        private static readonly JsonSerializerOptions IdempotencyJson = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
        };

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
