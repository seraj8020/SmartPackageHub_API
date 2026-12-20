namespace HubManagement.Application.Support.Services
{
    /// <summary>Default general-support SLA targets. Rights tickets use US-SPH-10 instead.</summary>
    public static class SupportSlaPolicy
    {
        public const string KindSupport = "Support";
        public const string KindRights = "Rights";

        public static bool IsRightsTicket(string? category, string? subject)
        {
            return ContainsRightsMarker(category) || ContainsRightsMarker(subject);
        }

        public static int FirstResponseBusinessHours(string priority) =>
            priority switch
            {
                "P1" => 4,
                "P3" => SupportSlaClock.HoursPerBusinessDay * 2,
                _ => SupportSlaClock.HoursPerBusinessDay,
            };

        public static int ResolutionBusinessHours(string priority) =>
            priority switch
            {
                "P1" => SupportSlaClock.HoursPerBusinessDay,
                "P3" => SupportSlaClock.HoursPerBusinessDay * 5,
                _ => SupportSlaClock.HoursPerBusinessDay * 3,
            };

        private static bool ContainsRightsMarker(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            return value.Contains("privacy", StringComparison.OrdinalIgnoreCase)
                || value.Contains("data rights", StringComparison.OrdinalIgnoreCase)
                || value.Contains("erasure", StringComparison.OrdinalIgnoreCase)
                || value.Contains("personal data", StringComparison.OrdinalIgnoreCase);
        }
    }
}
