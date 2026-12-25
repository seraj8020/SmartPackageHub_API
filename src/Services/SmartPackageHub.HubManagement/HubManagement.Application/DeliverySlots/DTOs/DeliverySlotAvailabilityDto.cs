using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.DeliverySlots.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class DeliverySlotAvailabilityDto
    {
        public DateOnly Date { get; set; }
        public IReadOnlyList<DeliverySlotWindowDto> Windows { get; init; } = Array.Empty<DeliverySlotWindowDto>();

        /// <summary>Present when availability was requested with a packageId.</summary>
        public int? ResidentBookingCount { get; set; }

        /// <summary>Present when availability was requested with a packageId.</summary>
        public int? RemainingRescheduleAttempts { get; set; }

        public int MaxRescheduleAttempts { get; set; } = 3;
    }
}
