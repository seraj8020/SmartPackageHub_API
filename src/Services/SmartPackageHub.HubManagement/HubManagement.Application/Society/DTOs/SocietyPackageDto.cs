using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Societies.DTOs
{
    /// <summary>
    /// Lean list payload for staff Receive / Handover / Deliver screens.
    /// </summary>
    [ExcludeFromCodeCoverage]
    public sealed class SocietyPackageDto
    {
        public Guid Id { get; set; }
        public Guid? ResidentId { get; set; }
        public Guid StaffUserId { get; set; }
        public string TrackingNumber { get; set; } = string.Empty;
        public string RecipientName { get; set; } = string.Empty;
        public DateTime ReceivedAt { get; set; }
        public DateTime? DeliveredAt { get; set; }
        public string? Courier { get; set; }
        public string? Category { get; set; }
        public double Weight { get; set; }
        public string? TowerWing { get; set; }
        public int? Floor { get; set; }
        public string FlatNumber { get; set; } = string.Empty;
        public string? ShelfCode { get; set; }
        public int? ShelfCapacity { get; set; }
        public bool IsColdStorage { get; set; }
        public string Status { get; set; } = string.Empty;
        public bool IsCod { get; set; }
        public decimal? CodAmount { get; set; }
        public string CodApprovalStatus { get; set; } = "None";
        public string? DeliverySlotStatus { get; set; }
        public string? DeliverySlotLabel { get; set; }
        public string? PreferredDeliveryMethod { get; set; }
        /// <summary>True when an intake arrival/parcel photo exists for this package.</summary>
        public bool HasArrivalPhoto { get; set; }

        /// <summary>Active authorized collector for pickup on behalf of the resident.</summary>
        public string? AuthorizedCollectorName { get; set; }
        public string? AuthorizedCollectorPhone { get; set; }
        public string? AuthorizedCollectorNote { get; set; }
    }
}
