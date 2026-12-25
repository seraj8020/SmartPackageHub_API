namespace HubManagement.Application.Support.Services
{
    /// <summary>
    /// Business clock for general support SLAs.
    /// Monday–Friday, 09:00–18:00 in the society timezone. One business day is 9 business hours.
    /// </summary>
    public static class SupportSlaClock
    {
        public const int BusinessOpenHour = 9;
        public const int BusinessCloseHour = 18;
        public const int HoursPerBusinessDay = BusinessCloseHour - BusinessOpenHour;

        public static DateTime AddBusinessHours(DateTime startUtc, int businessHours, string? timeZoneId)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(businessHours);
            if (businessHours == 0)
                return ToUtc(startUtc);

            var timeZone = ResolveTimeZone(timeZoneId);
            var cursor = TimeZoneInfo.ConvertTimeFromUtc(ToUtc(startUtc), timeZone);
            cursor = AlignToBusinessTime(cursor);
            var remainingMinutes = businessHours * 60;

            while (remainingMinutes > 0)
            {
                var close = cursor.Date.AddHours(BusinessCloseHour);
                var available = (int)Math.Floor((close - cursor).TotalMinutes);
                if (available <= 0)
                {
                    cursor = NextBusinessOpen(cursor);
                    continue;
                }

                if (remainingMinutes <= available)
                {
                    cursor = cursor.AddMinutes(remainingMinutes);
                    remainingMinutes = 0;
                }
                else
                {
                    remainingMinutes -= available;
                    cursor = NextBusinessOpen(cursor);
                }
            }

            return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(cursor, DateTimeKind.Unspecified), timeZone);
        }

        public static DateTime AddBusinessDays(DateTime startUtc, int businessDays, string? timeZoneId) =>
            AddBusinessHours(startUtc, businessDays * HoursPerBusinessDay, timeZoneId);

        public static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
        {
            var id = string.IsNullOrWhiteSpace(timeZoneId) ? "Asia/Kolkata" : timeZoneId.Trim();
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
                return FallbackIndiaOrUtc();
            }
            catch (InvalidTimeZoneException)
            {
                return FallbackIndiaOrUtc();
            }
        }

        private static DateTime AlignToBusinessTime(DateTime local)
        {
            var cursor = local;
            while (IsWeekend(cursor) || cursor.TimeOfDay >= TimeSpan.FromHours(BusinessCloseHour))
                cursor = NextBusinessOpen(cursor);

            if (cursor.TimeOfDay < TimeSpan.FromHours(BusinessOpenHour))
                cursor = cursor.Date.AddHours(BusinessOpenHour);

            return cursor;
        }

        private static DateTime NextBusinessOpen(DateTime local)
        {
            var next = local.Date.AddDays(1).AddHours(BusinessOpenHour);
            while (IsWeekend(next))
                next = next.AddDays(1);
            return next;
        }

        private static bool IsWeekend(DateTime local) =>
            local.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

        private static TimeZoneInfo FallbackIndiaOrUtc()
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
            }
            catch (TimeZoneNotFoundException)
            {
                return TimeZoneInfo.Utc;
            }
            catch (InvalidTimeZoneException)
            {
                return TimeZoneInfo.Utc;
            }
        }

        private static DateTime ToUtc(DateTime value) =>
            value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value.ToUniversalTime(), DateTimeKind.Utc);
    }
}
