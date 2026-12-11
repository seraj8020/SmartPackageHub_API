namespace HubManagement.Application.HubResidents.Services
{
    /// <summary>
    /// Daily collection reminder slots: one per day at the society's local reminder time.
    /// A waiting package is included in a slot only if it was already overdue at that slot.
    /// </summary>
    public static class CollectionReminderSchedule
    {
        /// <summary>Latest reminder slot at or before <paramref name="nowUtc"/>, in UTC.</summary>
        public static DateTime LatestSlotUtc(DateTime nowUtc, TimeOnly localReminderTime, TimeZoneInfo timeZone)
        {
            ArgumentNullException.ThrowIfNull(timeZone);
            var utcNow = DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc);
            var localNow = TimeZoneInfo.ConvertTimeFromUtc(utcNow, timeZone);
            var todaySlotLocal = localNow.Date.Add(localReminderTime.ToTimeSpan());
            var slotLocal = localNow >= todaySlotLocal ? todaySlotLocal : todaySlotLocal.AddDays(-1);
            return TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(slotLocal, DateTimeKind.Unspecified),
                timeZone);
        }

        public static bool IsDue(
            DateTime waitingSinceUtc,
            int overdueAfterHours,
            DateTime? dismissedAtUtc,
            DateTime slotUtc)
        {
            var overdueAtUtc = waitingSinceUtc.AddHours(overdueAfterHours);
            if (overdueAtUtc > slotUtc)
                return false;

            return dismissedAtUtc is null || dismissedAtUtc.Value < slotUtc;
        }
    }
}
