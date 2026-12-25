using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.DeliverySlots.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class SocietyDeliverySlotWindowDto
    {
        public Guid Id { get; set; }
        public Guid SocietyId { get; set; }
        public string StartTime { get; set; } = string.Empty;
        public string EndTime { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public int Capacity { get; set; }
        public bool IsDefault { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; }
    }
}
