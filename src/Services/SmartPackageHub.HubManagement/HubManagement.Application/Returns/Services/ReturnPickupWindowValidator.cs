using HubManagement.Core.Hubs.Entities;

namespace HubManagement.Application.Returns.Services
{
    /// <summary>
    /// Validates resident-selected return pickup windows using the society's wall-clock timezone convention.
    /// </summary>
    public static class ReturnPickupWindowValidator
    {
        private const string FallbackTimeZoneId = "Asia/Kolkata";
        private const int MaxAdvanceDays = 14;

        public static string? Validate(
            DateTime? startUtc,
            DateTime? endUtc,
            Society? society,
            DateTime? utcNow = null)
        {
            if (!startUtc.HasValue && !endUtc.HasValue)
                return null;

            if (!startUtc.HasValue || !endUtc.HasValue)
                return "Both pickup window start and end times are required.";

            var start = NormalizeUtc(startUtc.Value);
            var end = NormalizeUtc(endUtc.Value);

            if (end <= start)
                return "Pickup window end time must be after start time.";

            if ((end - start) > TimeSpan.FromHours(12))
                return "Pickup window cannot exceed 12 hours.";

            var timeZone = ResolveTimeZone(society?.TimeZoneId);
            var localNow = TimeZoneInfo.ConvertTimeFromUtc(utcNow ?? DateTime.UtcNow, timeZone);
            var localToday = DateOnly.FromDateTime(localNow);
            var pickupDate = DateOnly.FromDateTime(start);

            if (pickupDate < localToday || (pickupDate == localToday && end.TimeOfDay <= localNow.TimeOfDay))
                return "Choose an upcoming pickup time window.";

            if (pickupDate > localToday.AddDays(MaxAdvanceDays))
                return $"Pickup date cannot be more than {MaxAdvanceDays} days ahead.";

            return null;
        }

        private static DateTime NormalizeUtc(DateTime value) =>
            value.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(value, DateTimeKind.Utc)
                : value.ToUniversalTime();

        private static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
        {
            if (!string.IsNullOrWhiteSpace(timeZoneId) &&
                TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var zone))
            {
                return zone;
            }

            if (TimeZoneInfo.TryFindSystemTimeZoneById(FallbackTimeZoneId, out var fallback))
                return fallback;

            if (TimeZoneInfo.TryFindSystemTimeZoneById("India Standard Time", out var windowsIndia))
                return windowsIndia;

            return TimeZoneInfo.CreateCustomTimeZone(
                FallbackTimeZoneId,
                TimeSpan.FromHours(5.5),
                FallbackTimeZoneId,
                FallbackTimeZoneId);
        }
    }
}
