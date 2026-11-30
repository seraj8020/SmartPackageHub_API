using SmartPackageHub.Domains.Abstractions.Entities;

namespace HubManagement.Core.Hubs.Entities
{
    /// <summary>
    /// Booked door-delivery time window for a package (separate from completed Delivery).
    /// Cancelled rows are retained as schedule-change audit history.
    /// </summary>
    public sealed class DeliverySlot : EntityBase, IAggregateRoot
    {
        public const string KindDefault = "default";
        public const string KindBooked = "booked";

        public Guid SocietyId { get; private set; }
        public Guid ResidentId { get; private set; }
        public Guid PackageId { get; private set; }
        public DateTime WindowStart { get; private set; }
        public DateTime WindowEnd { get; private set; }
        public string Status { get; private set; }
        /// <summary>Immutable kind (`default` / `booked`) retained after cancel for audit.</summary>
        public string SlotKind { get; private set; }
        public string Notes { get; private set; }
        public DateTime CreatedAtUtc { get; private set; }
        public DateTime? CancelledAtUtc { get; private set; }

        private DeliverySlot(
            Guid societyId,
            Guid residentId,
            Guid packageId,
            DateTime windowStart,
            DateTime windowEnd,
            string status,
            string slotKind,
            string notes,
            DateTime createdAtUtc)
        {
            SocietyId = societyId;
            ResidentId = residentId;
            PackageId = packageId;
            WindowStart = windowStart;
            WindowEnd = windowEnd;
            Status = status;
            SlotKind = slotKind;
            Notes = notes;
            CreatedAtUtc = createdAtUtc;
        }

        public static DeliverySlot Create(
            Guid societyId,
            Guid residentId,
            Guid packageId,
            DateTime windowStart,
            DateTime windowEnd,
            string status = "booked",
            string? notes = null)
        {
            if (societyId == Guid.Empty)
                throw new ArgumentException("Society is required.", nameof(societyId));
            if (residentId == Guid.Empty)
                throw new ArgumentException("Resident is required.", nameof(residentId));
            if (packageId == Guid.Empty)
                throw new ArgumentException("Package is required.", nameof(packageId));
            if (windowStart >= windowEnd)
                throw new ArgumentException("Window start must be before window end.", nameof(windowStart));

            var normalizedStatus = string.IsNullOrWhiteSpace(status) ? KindBooked : status.Trim();
            var kind = string.Equals(normalizedStatus, KindDefault, StringComparison.OrdinalIgnoreCase)
                ? KindDefault
                : KindBooked;

            return new DeliverySlot(
                societyId,
                residentId,
                packageId,
                windowStart,
                windowEnd,
                normalizedStatus,
                kind,
                notes?.Trim() ?? string.Empty,
                DateTime.UtcNow);
        }

        public void Cancel()
        {
            if (string.Equals(Status, "cancelled", StringComparison.OrdinalIgnoreCase))
                return;

            Status = "cancelled";
            CancelledAtUtc = DateTime.UtcNow;
        }

        /// <summary>Moves a system-default window forward (e.g. next 6–9 while package stays at hub).</summary>
        public void Reschedule(DateTime windowStart, DateTime windowEnd)
        {
            if (windowStart >= windowEnd)
                throw new ArgumentException("Window start must be before window end.", nameof(windowStart));
            WindowStart = windowStart;
            WindowEnd = windowEnd;
        }
    }
}
