using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.DeliverySlots.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class SocietyDeliverySlotWindowInput
    {
        public Guid? Id { get; set; }
        public string StartTime { get; set; } = string.Empty;
        public string EndTime { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public int Capacity { get; set; } = 5;
        public bool IsDefault { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
