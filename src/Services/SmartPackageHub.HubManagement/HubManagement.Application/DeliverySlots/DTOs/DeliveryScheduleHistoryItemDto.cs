using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.DeliverySlots.DTOs
{
    /// <summary>One retained schedule change for a package (active or superseded).</summary>
    [ExcludeFromCodeCoverage]
    public sealed class DeliveryScheduleHistoryItemDto
    {
        public Guid Id { get; set; }
        public string Action { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public DateTime WindowStart { get; set; }
        public DateTime WindowEnd { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public DateTime? CancelledAtUtc { get; set; }
        public string? Notes { get; set; }
        public bool IsCurrent { get; set; }
    }
}
