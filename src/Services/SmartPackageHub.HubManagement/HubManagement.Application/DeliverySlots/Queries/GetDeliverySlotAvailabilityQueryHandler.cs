using AutoMapper;
using HubManagement.Application.DeliverySlots.DTOs;
using HubManagement.Application.DeliverySlots.Helpers;
using HubManagement.Application.DeliverySlots.Services;
using HubManagement.Core.Hubs.Entities;
using SmartPackageHub.Applications.Abstractions.Queries;
using SmartPackageHub.Applications.Abstractions.Repositories;

namespace HubManagement.Application.DeliverySlots.Queries
{
    public sealed class GetDeliverySlotAvailabilityQueryHandler
        : QueryHandler<GetDeliverySlotAvailabilityQuery, DeliverySlotAvailabilityDto?>
    {
        private const string FallbackTimeZoneId = "Asia/Kolkata";

        private readonly IRepository<DeliverySlot> _slots;
        private readonly IRepository<SocietyDeliverySlotWindow> _windows;
        private readonly IRepository<Society> _societies;

        public GetDeliverySlotAvailabilityQueryHandler(
            IMapper mapper,
            IRepository<DeliverySlot> slots,
            IRepository<SocietyDeliverySlotWindow> windows,
            IRepository<Society> societies) : base(mapper)
        {
            _slots = slots;
            _windows = windows;
            _societies = societies;
        }

        protected override async Task<DeliverySlotAvailabilityDto?> HandleAsync(
            GetDeliverySlotAvailabilityQuery request)
        {
            ArgumentNullException.ThrowIfNull(request);
            var dayStart = request.Date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            var dayEnd = dayStart.AddDays(1);
            var bookings = _slots
                .FetchMulti(slot =>
                    slot.SocietyId == request.SocietyId &&
                    slot.Status != DeliverySlotWindows.StatusCancelled &&
                    slot.WindowStart >= dayStart &&
                    slot.WindowStart < dayEnd)
                .ToList();

            var society = await _societies.GetByIdAsync(request.SocietyId).ConfigureAwait(false);
            var timeZone = ResolveTimeZone(society?.TimeZoneId);
            var localNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone);
            var localToday = DateOnly.FromDateTime(localNow);

            var configured = SocietyDeliverySlotWindowCatalog.GetActiveWindows(_windows, request.SocietyId);
            var windows = configured.Select(window =>
            {
                var windowStart = dayStart.Add(window.Start);
                var windowEnd = dayStart.Add(window.End);
                // Capacity for resident booking counts explicit bookings only — system
                // defaults should not fill capacity math.
                var booked = bookings.Count(slot =>
                    slot.WindowStart == windowStart &&
                    slot.WindowEnd == windowEnd &&
                    !DeliverySlotWindows.IsSystemDefault(slot.Status));
                var remaining = Math.Max(0, window.Capacity - booked);
                return new DeliverySlotWindowDto
                {
                    WindowStart = windowStart,
                    WindowEnd = windowEnd,
                    Label = window.Label,
                    Capacity = window.Capacity,
                    BookedCount = booked,
                    Remaining = remaining,
                    IsFull = remaining == 0,
                    IsDefaultWindow = window.IsDefault,
                    // Past days are fully closed; today closes any window that has already started
                    // (includes the in-progress slot — e.g. 11–1 when local now is 12:30).
                    IsPast = request.Date < localToday ||
                             (request.Date == localToday && window.Start <= localNow.TimeOfDay),
                };
            }).ToList();

            int? residentBookingCount = null;
            int? remainingAttempts = null;
            if (request.PackageId is Guid packageId && packageId != Guid.Empty)
            {
                residentBookingCount = CountResidentBookings(packageId);
                remainingAttempts = Math.Max(
                    0,
                    DeliverySlotWindows.MaxResidentBookingsPerPackage - residentBookingCount.Value);
            }

            return new DeliverySlotAvailabilityDto
            {
                Date = request.Date,
                Windows = windows,
                ResidentBookingCount = residentBookingCount,
                RemainingRescheduleAttempts = remainingAttempts,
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

        private static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
        {
            if (!string.IsNullOrWhiteSpace(timeZoneId) &&
                TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var zone))
            {
                return zone;
            }

            if (TimeZoneInfo.TryFindSystemTimeZoneById(FallbackTimeZoneId, out var fallback))
                return fallback;

            // Windows hosts may only know "India Standard Time".
            if (TimeZoneInfo.TryFindSystemTimeZoneById("India Standard Time", out var windowsIndia))
                return windowsIndia;

            return TimeZoneInfo.CreateCustomTimeZone(
                FallbackTimeZoneId,
                TimeSpan.FromHours(5.5),
                FallbackTimeZoneId,
                FallbackTimeZoneId);
        }
    }
}
