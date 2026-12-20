using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.Common.ConfigOptions
{
    /// <summary>
    /// Scheduled pickup OTP purge (ENG-DPDP-03 OTP clock). Login OTPs stay in short-lived cache only.
    /// </summary>
    [ExcludeFromCodeCoverage]
    public sealed class OtpRetentionPurgeOptions
    {
        public const string SectionName = "OtpRetentionPurge";

        /// <summary>When false, the worker idles.</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>How often the worker wakes (minutes).</summary>
        public int PollMinutes { get; set; } = 60;

        /// <summary>
        /// Days after package Delivered before pickup OTP rows are deleted (default 7).
        /// </summary>
        public int PostDeliveryGraceDays { get; set; } = 7;

        /// <summary>Max OTP rows deleted per wake.</summary>
        public int BatchSize { get; set; } = 500;

        /// <summary>Optional UserId for AuditLog FK (defaults to PlatformAdmin seed / first admin).</summary>
        public Guid? AuditActorUserId { get; set; }
    }
}
