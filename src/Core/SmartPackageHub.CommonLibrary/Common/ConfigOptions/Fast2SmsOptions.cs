using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.Common.ConfigOptions
{
    [ExcludeFromCodeCoverage]
    public sealed class Fast2SmsOptions
    {
        public const string SectionName = "Fast2Sms";

        /// <summary>Authorization header value from Fast2SMS dashboard (use test/sandbox key in Development).</summary>
        public string ApiKey { get; set; } = string.Empty;

        public Uri BaseUrl { get; set; } = new("https://www.fast2sms.com");

        /// <summary>Quick SMS route "q" for test keys; use "dlt" in production with SenderId + DltTemplates.</summary>
        public string Route { get; set; } = "q";

        /// <summary>DLT Principal Entity (PE) ID. Required when Route is dlt — fail closed if missing.</summary>
        public string PrincipalEntityId { get; set; } = string.Empty;

        /// <summary>DLT-approved Sender ID / header (e.g. SHPOTP). Required when Route is dlt.</summary>
        public string SenderId { get; set; } = "SHPOTP";

        /// <summary>
        /// Per-use-case DLT template Message IDs (Login OTP, Pickup OTP, Parcel ready / service alert).
        /// Required when Route is dlt — fail closed if the resolved template ID is missing.
        /// </summary>
        public DltTemplateIdsOptions DltTemplates { get; set; } = new();

        /// <summary>
        /// Legacy single template ID. Used only as last-resort fallback when a specific
        /// <see cref="DltTemplates"/> entry is empty (ops should migrate to per-template IDs).
        /// </summary>
        public string DltMessageId { get; set; } = string.Empty;

        /// <summary>Max outbound SMS submissions per second (provider throughput).</summary>
        public double MaxSendsPerSecond { get; set; } = 1;

        public bool Enabled { get; set; } = true;

        public bool IsDltRoute()
        {
            var route = string.IsNullOrWhiteSpace(Route) ? "q" : Route.Trim();
            return string.Equals(route, "dlt", StringComparison.OrdinalIgnoreCase)
                || string.Equals(route, "dlt_manual", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Resolves the DLT message/template ID for a transactional template key.</summary>
        public string? ResolveTemplateMessageId(string? templateKey)
        {
            if (string.IsNullOrWhiteSpace(templateKey))
                return null;

            string? specific = null;
            if (string.Equals(templateKey, "LoginOtp", StringComparison.OrdinalIgnoreCase))
                specific = DltTemplates?.LoginOtp;
            else if (string.Equals(templateKey, "PickupOtp", StringComparison.OrdinalIgnoreCase))
                specific = DltTemplates?.PickupOtp;
            else if (string.Equals(templateKey, "ParcelReady", StringComparison.OrdinalIgnoreCase))
                specific = DltTemplates?.ParcelReady;

            if (!string.IsNullOrWhiteSpace(specific))
                return specific.Trim();

            return string.IsNullOrWhiteSpace(DltMessageId) ? null : DltMessageId.Trim();
        }
    }
}
