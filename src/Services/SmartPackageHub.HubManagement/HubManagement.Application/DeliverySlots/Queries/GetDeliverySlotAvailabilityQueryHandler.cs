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
        private readonly IRepository<DeliverySlot> _slots;
        private readonly IRepository<SocietyDeliverySlotWindow> _windows;

        public GetDeliverySlotAvailabilityQueryHandler(
            IMapper mapper,
            IRepository<DeliverySlot> slots,
            IRepository<SocietyDeliverySlotWindow> windows) : base(mapper)
        {
            _slots = slots;
            _windows = windows;
        }

        protected override Task<DeliverySlotAvailabilityDto?> HandleAsync(GetDeliverySlotAvailabilityQuery request)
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
                };
            }).ToList();

            return Task.FromResult<DeliverySlotAvailabilityDto?>(new DeliverySlotAvailabilityDto
            {
                Date = request.Date,
                Windows = windows,
            });
        }
    }
}
