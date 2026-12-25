using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.Common.ConfigOptions
{
    /// <summary>
    /// Current privacy notice / policy versions. Bump either value to re-prompt residents.
    /// Keep in sync with Mobile/UI notice copy when the text changes materially.
    /// </summary>
    [ExcludeFromCodeCoverage]
    public sealed class ConsentNoticeOptions
    {
        public const string SectionName = "ConsentNotice";

        public string NoticeVersion { get; set; } = "2026-12-14";

        public string PolicyVersion { get; set; } = "2026-12-14";

        /// <summary>Absolute URL to the hosted Privacy Policy page (opened from Web and Mobile).</summary>
#pragma warning disable CA1056 // Bound from appsettings as a plain string URL.
        public string PrivacyPolicyUrl { get; set; } = "https://smartpackagehub.com/privacy-policy.html";
#pragma warning restore CA1056
    }
}
