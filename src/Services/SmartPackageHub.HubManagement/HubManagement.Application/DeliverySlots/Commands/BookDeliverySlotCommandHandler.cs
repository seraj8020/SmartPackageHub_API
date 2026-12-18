using HubManagement.Application.DeliverySlots.DTOs;
using HubManagement.Application.DeliverySlots.Helpers;
using HubManagement.Application.DeliverySlots.Services;
using HubManagement.Application.HubResidents.Services;
using HubManagement.Core.Hubs.Entities;
using HubManagement.Core.Hubs.Models;
using Microsoft.Extensions.Logging;
using SmartPackageHub.Applications.Abstractions.Commands;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.DeliverySlots.Commands
{
    public sealed class BookDeliverySlotCommandHandler
        : CreateCommandHandler<BookDeliverySlotCommand, BookDeliverySlotResult>
    {
        private static readonly Action<ILogger, Guid, Guid, Exception?> LogSlotBooked =
            LoggerMessage.Define<Guid, Guid>(
                LogLevel.Information,
                new EventId(1, nameof(BookDeliverySlotCommandHandler)),
                "Booked delivery slot {SlotId} for package {PackageId}");

        private static readonly Action<ILogger, Guid, string, Exception?> LogPreferenceSaved =
            LoggerMessage.Define<Guid, string>(
                LogLevel.Information,
                new EventId(2, nameof(BookDeliverySlotCommandHandler)),
                "Saved delivery preference {Method} for package {PackageId}");

        private const string FallbackTimeZoneId = "Asia/Kolkata";

        private readonly IRepository<Package> _packages;
        private readonly IRepository<DeliverySlot> _slots;
        private readonly IRepository<SocietyDeliverySlotWindow> _windows;
        private readonly IRepository<Resident> _residents;
        private readonly IRepository<VacationHold> _vacationHolds;
        private readonly IRepository<Society> _societies;
        private readonly ILogger<BookDeliverySlotCommandHandler> _logger;

        public BookDeliverySlotCommandHandler(
            IRepository<Package> packages,
            IRepository<DeliverySlot> slots,
            IRepository<SocietyDeliverySlotWindow> windows,
            IRepository<Resident> residents,
            IRepository<VacationHold> vacationHolds,
            IRepository<Society> societies,
            ILogger<BookDeliverySlotCommandHandler> logger,
            IUnitOfWork unitOfWork) : base(unitOfWork)
        {
            _packages = packages;
            _slots = slots;
            _windows = windows;
            _residents = residents;
            _vacationHolds = vacationHolds;
            _societies = societies;
            _logger = logger;
        }

        public override async Task<BookDeliverySlotResult> Handle(
            BookDeliverySlotCommand request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            var payload = request.Request ?? throw new ArgumentNullException(nameof(request));
            var method = NormalizeMethod(payload.PreferredDeliveryMethod);

            var package = await _packages.GetByIdAsync(payload.PackageId).ConfigureAwait(false);
            var guard = await ValidatePackageAndResidentAsync(package, payload).ConfigureAwait(false);
            if (guard is not null)
                return guard;

            if (string.Equals(method, "CounterPickup", StringComparison.Ordinal))
                return await SaveCounterPickupAsync(package!, cancellationToken).ConfigureAwait(false);

            return await SaveDoorDeliveryAsync(package!, payload, cancellationToken).ConfigureAwait(false);
        }

        private async Task<BookDeliverySlotResult> SaveCounterPickupAsync(
            Package package,
            CancellationToken cancellationToken)
        {
            CancelActiveSlots(package.Id);
            package.SetPreferredDeliveryMethod("CounterPickup");
            _packages.Update(package);
            await UnitOfWork!.CommitAsync(cancellationToken).ConfigureAwait(false);
            LogPreferenceSaved(_logger, package.Id, "CounterPickup", null);
            return new BookDeliverySlotResult
            {
                Found = true,
                Succeeded = true,
                Message = "Counter pickup selected. Package will stay at the hub shelf.",
            };
        }

        private async Task<BookDeliverySlotResult> SaveDoorDeliveryAsync(
            Package package,
            BookDeliverySlotRequest request,
            CancellationToken cancellationToken)
        {
            var configured = SocietyDeliverySlotWindowCatalog.GetActiveWindows(_windows, request.SocietyId);
            if (!DeliverySlotWindows.TryResolveWindow(
                    configured,
                    request.WindowStart,
                    request.WindowEnd,
                    out var matchedWindow))
            {
                var labels = string.Join(", ", configured.Where(window => !window.IsDefault).Select(window => window.Label));
                return new BookDeliverySlotResult
                {
                    Found = true,
                    Succeeded = false,
                    Message = labels.Length > 0
                        ? $"Choose a valid delivery window ({labels})."
                        : "Choose a valid delivery window.",
                };
            }

            // Society default is already set at shelving — residents change away from it.
            if (matchedWindow.IsDefault)
            {
                return new BookDeliverySlotResult
                {
                    Found = true,
                    Succeeded = false,
                    Message = $"{matchedWindow.Label} is already the default door window. Choose another window to change it.",
                };
            }

            var pastBlock = await TryBlockPastOrStartedWindowAsync(request, matchedWindow).ConfigureAwait(false);
            if (pastBlock is not null)
                return pastBlock;

            var vacationBlock = await TryBlockForVacationHoldAsync(package, request).ConfigureAwait(false);
            if (vacationBlock is not null)
                return vacationBlock;

            var activeForPackage = _slots
                .FetchMulti(slot =>
                    slot.PackageId == request.PackageId &&
                    slot.Status != DeliverySlotWindows.StatusCancelled)
                .FirstOrDefault();

            // Idempotent: already on this window.
            if (activeForPackage is not null &&
                !DeliverySlotWindows.IsSystemDefault(activeForPackage.Status) &&
                activeForPackage.WindowStart == request.WindowStart &&
                activeForPackage.WindowEnd == request.WindowEnd)
            {
                package.SetPreferredDeliveryMethod("DoorDelivery");
                _packages.Update(package);
                await UnitOfWork!.CommitAsync(cancellationToken).ConfigureAwait(false);
                return SuccessWithAttempts(
                    "Door delivery slot already booked for this window.",
                    Map(activeForPackage, package),
                    CountResidentBookings(request.PackageId));
            }

            var capacityBlock = TryBlockFullWindow(request, matchedWindow);
            if (capacityBlock is not null)
                return capacityBlock;

            // Replace default or previous booked window; cancelled rows stay as audit history.
            var isReschedule = activeForPackage is not null &&
                !DeliverySlotWindows.IsSystemDefault(activeForPackage.Status);
            var priorResidentBookings = CountResidentBookings(request.PackageId);
            var limitBlock = TryBlockRescheduleLimit(priorResidentBookings);
            if (limitBlock is not null)
                return limitBlock;

            if (activeForPackage is not null)
                activeForPackage.Cancel();

            var slot = DeliverySlot.Create(
                request.SocietyId,
                request.ResidentId,
                request.PackageId,
                request.WindowStart,
                request.WindowEnd,
                DeliverySlotWindows.StatusBooked,
                request.Notes);

            package.SetPreferredDeliveryMethod("DoorDelivery");
            _packages.Update(package);
            _slots.Insert(slot);
            await UnitOfWork!.CommitAsync(cancellationToken).ConfigureAwait(false);
            LogSlotBooked(_logger, slot.Id, package.Id, null);

            var usedAfter = priorResidentBookings + 1;
            return SuccessWithAttempts(
                isReschedule ? "Door delivery schedule updated." : "Door delivery slot booked.",
                Map(slot, package),
                usedAfter);
        }

        private BookDeliverySlotResult? TryBlockFullWindow(
            BookDeliverySlotRequest request,
            DeliverySlotWindowDefinition matchedWindow)
        {
            var dayStart = request.WindowStart.Date;
            var dayEnd = dayStart.AddDays(1);
            var bookedInWindow = _slots
                .FetchMulti(slot =>
                    slot.SocietyId == request.SocietyId &&
                    slot.Status != DeliverySlotWindows.StatusCancelled &&
                    slot.Status != DeliverySlotWindows.StatusDefault &&
                    slot.WindowStart >= dayStart &&
                    slot.WindowStart < dayEnd &&
                    slot.WindowStart == request.WindowStart &&
                    slot.WindowEnd == request.WindowEnd &&
                    slot.PackageId != request.PackageId)
                .Count();

            if (bookedInWindow < matchedWindow.Capacity)
                return null;

            return new BookDeliverySlotResult
            {
                Found = true,
                Conflict = true,
                Succeeded = false,
                Message = "This delivery window is full.",
            };
        }

        private static BookDeliverySlotResult? TryBlockRescheduleLimit(int priorResidentBookings)
        {
            if (priorResidentBookings < DeliverySlotWindows.MaxResidentBookingsPerPackage)
                return null;

            return new BookDeliverySlotResult
            {
                Found = true,
                Succeeded = false,
                Message =
                    $"You've used all {DeliverySlotWindows.MaxResidentBookingsPerPackage} delivery schedule changes for this package.",
                ResidentBookingCount = priorResidentBookings,
                RemainingRescheduleAttempts = 0,
                MaxRescheduleAttempts = DeliverySlotWindows.MaxResidentBookingsPerPackage,
            };
        }

        private static BookDeliverySlotResult SuccessWithAttempts(
            string leadMessage,
            DeliverySlotDto slot,
            int usedCount)
        {
            var remaining = Math.Max(0, DeliverySlotWindows.MaxResidentBookingsPerPackage - usedCount);
            var remainingLabel = remaining == 1 ? "1 attempt left" : $"{remaining} attempts left";
            return new BookDeliverySlotResult
            {
                Found = true,
                Succeeded = true,
                Message = $"{leadMessage} {remainingLabel} for rescheduling.",
                Slot = slot,
                ResidentBookingCount = usedCount,
                RemainingRescheduleAttempts = remaining,
                MaxRescheduleAttempts = DeliverySlotWindows.MaxResidentBookingsPerPackage,
            };
        }

        private int CountResidentBookings(Guid packageId) =>
            _slots.FetchMulti(
                    slot =>
                        slot.PackageId == packageId &&
                        slot.SlotKind == DeliverySlot.KindBooked,
                    noTracking: true)
                .Count();

        private async Task<BookDeliverySlotResult?> ValidatePackageAndResidentAsync(
            Package? package,
            BookDeliverySlotRequest request)
        {
            if (package == null)
            {
                return new BookDeliverySlotResult
                {
                    Found = false,
                    Succeeded = false,
                    Message = "Package not found.",
                };
            }

            if (package.Status == PackageStatus.Delivered)
            {
                return new BookDeliverySlotResult
                {
                    Found = true,
                    Conflict = true,
                    Succeeded = false,
                    Message = "Package is already delivered.",
                };
            }

            if (package.SocietyId != request.SocietyId || package.ResidentId != request.ResidentId)
            {
                return new BookDeliverySlotResult
                {
                    Found = true,
                    Succeeded = false,
                    Message = "Package does not match the resident or society.",
                };
            }

            var resident = await _residents.GetByIdAsync(request.ResidentId).ConfigureAwait(false);
            if (resident == null)
            {
                return new BookDeliverySlotResult
                {
                    Found = false,
                    Succeeded = false,
                    Message = "Resident not found.",
                };
            }

            return null;
        }

        private void CancelActiveSlots(Guid packageId)
        {
            var active = _slots
                .FetchMulti(slot =>
                    slot.PackageId == packageId &&
                    slot.Status != DeliverySlotWindows.StatusCancelled)
                .ToList();
            foreach (var slot in active)
                slot.Cancel();
        }

        private static string NormalizeMethod(string? method)
        {
            if (string.IsNullOrWhiteSpace(method))
                return "DoorDelivery";
            if (string.Equals(method, "CounterPickup", StringComparison.OrdinalIgnoreCase))
                return "CounterPickup";
            return "DoorDelivery";
        }

        private async Task<BookDeliverySlotResult?> TryBlockPastOrStartedWindowAsync(
            BookDeliverySlotRequest request,
            DeliverySlotWindowDefinition matchedWindow)
        {
            var society = await _societies.GetByIdAsync(request.SocietyId).ConfigureAwait(false);
            var timeZone = ResolveTimeZone(society?.TimeZoneId);
            var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone);
            var localToday = DateOnly.FromDateTime(localNow);
            // Availability stores window days as UTC calendar dates with local wall-clock hours.
            var bookingDay = DateOnly.FromDateTime(request.WindowStart);

            if (bookingDay < localToday ||
                (bookingDay == localToday && matchedWindow.Start <= localNow.TimeOfDay))
            {
                return new BookDeliverySlotResult
                {
                    Found = true,
                    Succeeded = false,
                    Message = "That delivery window has already started or passed. Choose a later window.",
                };
            }

            return null;
        }

        private static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
        {
            if (!string.IsNullOrWhiteSpace(timeZoneId) &&
                TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var zone))
            {
                return zone;
            }

            if (TimeZoneInfo.TryFindSystemTimeZoneById(FallbackTimeZoneId, out var fallback))
                return fallback;

            if (TimeZoneInfo.TryFindSystemTimeZoneById("India Standard Time", out var windowsIndia))
                return windowsIndia;

            return TimeZoneInfo.CreateCustomTimeZone(
                FallbackTimeZoneId,
                TimeSpan.FromHours(5.5),
                FallbackTimeZoneId,
                FallbackTimeZoneId);
        }

        private async Task<BookDeliverySlotResult?> TryBlockForVacationHoldAsync(
            Package package,
            BookDeliverySlotRequest request)
        {
            var coveringHold = await VacationHoldLookup.FindCoveringAsync(
                _vacationHolds,
                request.ResidentId,
                request.WindowStart.Date).ConfigureAwait(false);
            if (coveringHold is null && !package.VacationHoldId.HasValue)
                return null;

            return new BookDeliverySlotResult
            {
                Found = true,
                Succeeded = false,
                Message = "Door delivery is paused while your vacation hold is active. Choose counter pickup or wait until the hold ends.",
            };
        }

        private static DeliverySlotDto Map(DeliverySlot slot, Package package) =>
            new()
            {
                Id = slot.Id,
                SocietyId = slot.SocietyId,
                ResidentId = slot.ResidentId,
                PackageId = slot.PackageId,
                WindowStart = slot.WindowStart,
                WindowEnd = slot.WindowEnd,
                Status = slot.Status,
                Notes = slot.Notes,
                PkgNumber = package.PkgNumber,
                Courier = package.CourierPartner,
            };
    }
}
