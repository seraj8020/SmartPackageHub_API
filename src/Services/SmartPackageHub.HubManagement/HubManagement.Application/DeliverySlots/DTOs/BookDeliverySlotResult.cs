using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.DeliverySlots.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class BookDeliverySlotResult
    {
        public bool Found { get; set; }
        public bool Conflict { get; set; }
        public bool Succeeded { get; set; }
        public string Message { get; set; } = string.Empty;
        public DeliverySlotDto? Slot { get; set; }

        /// <summary>Resident door bookings used for this package (excludes system default).</summary>
        public int ResidentBookingCount { get; set; }

        /// <summary>How many more resident schedule changes are allowed.</summary>
        public int RemainingRescheduleAttempts { get; set; }

        public int MaxRescheduleAttempts { get; set; } = 3;
    }
}
