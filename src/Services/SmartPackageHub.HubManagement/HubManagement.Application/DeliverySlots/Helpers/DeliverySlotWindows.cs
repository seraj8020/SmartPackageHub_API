namespace HubManagement.Application.DeliverySlots.Helpers
{
    internal static class DeliverySlotWindows
    {
        public const int FallbackCapacityPerWindow = 5;
        /// <summary>
        /// Max resident door bookings per package (first schedule + reschedules).
        /// System default windows do not count.
        /// </summary>
        public const int MaxResidentBookingsPerPackage = 3;
        public const string StatusBooked = "booked";
        public const string StatusDefault = "default";
        public const string StatusCancelled = "cancelled";

        /// <summary>Built-in fallback when a society has no configured windows yet.</summary>
        public static readonly DeliverySlotWindowDefinition FallbackDefaultWindow =
            new(TimeSpan.FromHours(18), TimeSpan.FromHours(21), "6-9", FallbackCapacityPerWindow, true);

        public static readonly DeliverySlotWindowDefinition[] FallbackDayWindows =
        [
            new(TimeSpan.FromHours(9), TimeSpan.FromHours(12), "9-12", FallbackCapacityPerWindow, false),
            new(TimeSpan.FromHours(12), TimeSpan.FromHours(15), "12-3", FallbackCapacityPerWindow, false),
            new(TimeSpan.FromHours(15), TimeSpan.FromHours(18), "3-6", FallbackCapacityPerWindow, false),
            FallbackDefaultWindow,
        ];

        public static bool TryResolveWindow(
            IReadOnlyList<DeliverySlotWindowDefinition> windows,
            DateTime windowStart,
            DateTime windowEnd,
            out DeliverySlotWindowDefinition matched)
        {
            matched = default;
            var start = windowStart.TimeOfDay;
            var end = windowEnd.TimeOfDay;
            foreach (var window in windows)
            {
                if (window.Start == start && window.End == end)
                {
                    matched = window;
                    return true;
                }
            }

            return false;
        }

        public static string LabelFor(DateTime windowStart, DateTime windowEnd) =>
            LabelFor(null, windowStart, windowEnd);

        public static string LabelFor(
            IReadOnlyList<DeliverySlotWindowDefinition>? windows,
            DateTime windowStart,
            DateTime windowEnd)
        {
            if (windows is not null &&
                TryResolveWindow(windows, windowStart, windowEnd, out var matched))
            {
                return matched.Label;
            }

            // Fallback: match built-ins, else raw clock range.
            if (TryResolveWindow(FallbackDayWindows, windowStart, windowEnd, out var fallback))
                return fallback.Label;

            return $"{windowStart:HH:mm}-{windowEnd:HH:mm}";
        }

        /// <summary>Current/next default window for the given default definition (UTC day convention).</summary>
        public static (DateTime Start, DateTime End) NextDefaultWindow(
            DateTime utcNow,
            DeliverySlotWindowDefinition defaultWindow)
        {
            var day = DateTime.SpecifyKind(utcNow.Date, DateTimeKind.Utc);
            var start = day.Add(defaultWindow.Start);
            var end = day.Add(defaultWindow.End);
            if (utcNow >= end)
            {
                start = start.AddDays(1);
                end = end.AddDays(1);
            }

            return (start, end);
        }

        public static DeliverySlotWindowDefinition RequireDefault(
            IReadOnlyList<DeliverySlotWindowDefinition> windows)
        {
            var configured = windows.FirstOrDefault(window => window.IsDefault);
            if (configured.Label is { Length: > 0 })
                return configured;
            return FallbackDefaultWindow;
        }

        public static bool IsActiveStatus(string status) =>
            !string.Equals(status, StatusCancelled, StringComparison.OrdinalIgnoreCase);

        public static bool IsSystemDefault(string status) =>
            string.Equals(status, StatusDefault, StringComparison.OrdinalIgnoreCase);
    }
}
