namespace HubManagement.Application.Support.Services
{
    public static class SupportSlaState
    {
        public const string OnTrack = "OnTrack";
        public const string Breached = "Breached";
        public const string Met = "Met";
        public const string Paused = "Paused";

        public static string ForClock(DateTime? dueAtUtc, DateTime? completedAtUtc, DateTime nowUtc, bool paused)
        {
            if (paused && !completedAtUtc.HasValue)
                return Paused;
            if (!dueAtUtc.HasValue)
                return OnTrack;
            if (completedAtUtc.HasValue)
                return completedAtUtc.Value <= dueAtUtc.Value ? Met : Breached;
            return nowUtc > dueAtUtc.Value ? Breached : OnTrack;
        }

        public static string Overall(string firstResponse, string resolution)
        {
            if (string.Equals(firstResponse, Breached, StringComparison.Ordinal) ||
                string.Equals(resolution, Breached, StringComparison.Ordinal))
                return Breached;
            if (string.Equals(firstResponse, Paused, StringComparison.Ordinal) ||
                string.Equals(resolution, Paused, StringComparison.Ordinal))
                return Paused;
            if (string.Equals(resolution, Met, StringComparison.Ordinal))
                return Met;
            return OnTrack;
        }
    }
}
