using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.Common.ConfigOptions
{
    /// <summary>
    /// Auth behaviour toggles. Used with FeatureFlags:SmsOtp for cheap local/dev login.
    /// </summary>
    [ExcludeFromCodeCoverage]
    public sealed class AuthOptions
    {
        public const string SectionName = "Auth";

        /// <summary>
        /// When FeatureFlags:SmsOtp is false, this fixed 6-digit OTP is accepted for resident login
        /// (instead of a random SMS code). Leave empty to generate a random OTP still returned in the API.
        /// </summary>
        public string? FixedLoginOtp { get; set; } = "123456";

        /// <summary>
        /// Login OTP cache TTL in minutes (must be ≤ 24h / 1440). Default 10. Removed on successful verify.
        /// </summary>
        public int LoginOtpTtlMinutes { get; set; } = 10;

        /// <summary>
        /// Resident tokens issued before resident sessions were stored server-side have no session entry.
        /// While true, such a token is accepted (and bound to that resident) instead of returning 401.
        /// Turn off once every resident has signed in again (session TTL is 30 days).
        /// </summary>
        public bool AllowLegacyResidentSessions { get; set; } = true;
    }
}
