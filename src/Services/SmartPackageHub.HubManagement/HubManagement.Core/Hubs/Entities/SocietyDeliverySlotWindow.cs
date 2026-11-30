using SmartPackageHub.Domains.Abstractions.Entities;

namespace HubManagement.Core.Hubs.Entities
{
    /// <summary>Configurable door-delivery time window for a society (replaces hardcoded 9-12 / 12-3 / 3-6 / 6-9).</summary>
    public sealed class SocietyDeliverySlotWindow : EntityBase, IAggregateRoot
    {
        public const int DefaultCapacity = 5;

        public Guid SocietyId { get; private set; }
        public TimeOnly StartTime { get; private set; }
        public TimeOnly EndTime { get; private set; }
        public string Label { get; private set; } = string.Empty;
        public int Capacity { get; private set; } = DefaultCapacity;
        public bool IsDefault { get; private set; }
        public int SortOrder { get; private set; }
        public bool IsActive { get; private set; } = true;

        private SocietyDeliverySlotWindow()
        {
        }

        private SocietyDeliverySlotWindow(
            Guid societyId,
            TimeOnly startTime,
            TimeOnly endTime,
            string label,
            int capacity,
            bool isDefault,
            int sortOrder)
        {
            SocietyId = societyId;
            StartTime = startTime;
            EndTime = endTime;
            Label = label;
            Capacity = capacity;
            IsDefault = isDefault;
            SortOrder = sortOrder;
            IsActive = true;
        }

        public static SocietyDeliverySlotWindow Create(
            Guid societyId,
            TimeOnly startTime,
            TimeOnly endTime,
            string label,
            int capacity,
            bool isDefault,
            int sortOrder)
        {
            if (societyId == Guid.Empty)
                throw new ArgumentException("Society is required.", nameof(societyId));
            if (startTime >= endTime)
                throw new ArgumentException("Start time must be before end time.", nameof(startTime));
            if (capacity < 1 || capacity > 500)
                throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be 1–500.");
            if (sortOrder < 0 || sortOrder > 1000)
                throw new ArgumentOutOfRangeException(nameof(sortOrder), "Sort order must be 0–1000.");

            var cleanLabel = (label ?? string.Empty).Trim();
            if (cleanLabel.Length is < 1 or > 40)
                throw new ArgumentException("Label must be between 1 and 40 characters.", nameof(label));

            return new SocietyDeliverySlotWindow(
                societyId,
                startTime,
                endTime,
                cleanLabel,
                capacity,
                isDefault,
                sortOrder);
        }

        public void Update(
            TimeOnly startTime,
            TimeOnly endTime,
            string label,
            int capacity,
            bool isDefault,
            int sortOrder,
            bool isActive)
        {
            if (startTime >= endTime)
                throw new ArgumentException("Start time must be before end time.", nameof(startTime));
            if (capacity < 1 || capacity > 500)
                throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be 1–500.");
            if (sortOrder < 0 || sortOrder > 1000)
                throw new ArgumentOutOfRangeException(nameof(sortOrder), "Sort order must be 0–1000.");

            var cleanLabel = (label ?? string.Empty).Trim();
            if (cleanLabel.Length is < 1 or > 40)
                throw new ArgumentException("Label must be between 1 and 40 characters.", nameof(label));

            StartTime = startTime;
            EndTime = endTime;
            Label = cleanLabel;
            Capacity = capacity;
            IsDefault = isDefault;
            SortOrder = sortOrder;
            IsActive = isActive;
        }
    }
}
