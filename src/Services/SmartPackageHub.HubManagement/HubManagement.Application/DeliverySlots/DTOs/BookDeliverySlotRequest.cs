using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.DeliverySlots.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class BookDeliverySlotRequest
    {
        public Guid SocietyId { get; set; }
        public Guid ResidentId { get; set; }
        public Guid PackageId { get; set; }
        public DateTime WindowStart { get; set; }
        public DateTime WindowEnd { get; set; }
        public string? Notes { get; set; }
        /// <summary>DoorDelivery or CounterPickup. Defaults to DoorDelivery when omitted.</summary>
        public string? PreferredDeliveryMethod { get; set; }
    }
}
