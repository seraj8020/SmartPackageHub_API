using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.DTOs
{
    /// <summary>
    /// Lean inbox / slot list payload for the resident app.
    /// </summary>
    [ExcludeFromCodeCoverage]
    public sealed class ResidentPackageDto
    {
        public Guid Id { get; set; }
        public string TrackingNumber { get; set; } = string.Empty;
        /// <summary>Courier AWB / airway bill when captured at intake.</summary>
        public string? CourierAwb { get; set; }
        public DateTime ReceivedAt { get; set; }
        public DateTime? ShelfAssignedAtUtc { get; set; }
        public string? Courier { get; set; }
        public string? Category { get; set; }
        public double Weight { get; set; }
        public double Length { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
        public string FlatNumber { get; set; } = string.Empty;
        public string? PkgNumber { get; set; }
        public string Status { get; set; } = string.Empty;
        public bool IsCod { get; set; }
        public decimal? CodAmount { get; set; }
        public string CodApprovalStatus { get; set; } = "None";
        public string? DeliverySlotStatus { get; set; }
        public string? DeliverySlotLabel { get; set; }
        public DateTime? DeliverySlotWindowStart { get; set; }
        public DateTime? DeliverySlotWindowEnd { get; set; }
        public string? PreferredDeliveryMethod { get; set; }

        /// <summary>True when hub intake recorded damage. Note/photo load via package detail only.</summary>
        public bool IsDamaged { get; set; }

        /// <summary>True when an arrival/parcel PackageImage exists — open package detail to view it.</summary>
        public bool HasArrivalPhoto { get; set; }

        /// <summary>Active authorized collector name when set.</summary>
        public string? AuthorizedCollectorName { get; set; }
        public string? AuthorizedCollectorPhone { get; set; }

        /// <summary>Hub slot code (e.g. A-12-3). Null when not yet shelved.</summary>
        public string? ShelfCode { get; set; }
        public string? ShelfTowerOrWing { get; set; }
        public string? ShelfZone { get; set; }
        public string? ShelfAisle { get; set; }
        public int? ShelfTier { get; set; }
        public bool IsColdStorage { get; set; }

        /// <summary>True when a shelved package has waited longer than the society overdue threshold (default 24h from shelf time).</summary>
        public bool IsOverdue { get; set; }
        public int HeldHours { get; set; }
        public int OverdueDays { get; set; }
    }
}
