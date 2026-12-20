using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.Common.ConfigOptions
{
    /// <summary>Shared ops notification targets for background job failures.</summary>
    [ExcludeFromCodeCoverage]
    public sealed class OpsJobAlertOptions
    {
        public const string SectionName = "OpsJobAlerts";

        /// <summary>Ops mailbox. Used when Email:Enabled is true.</summary>
        public string? AlertEmail { get; set; }

        /// <summary>Optional HTTPS webhook (Slack/Teams/ops) POSTed on job failure.</summary>
        public Uri? AlertWebhookUrl { get; set; }

        /// <summary>Seconds between health and error-spike checks.</summary>
        public int MonitorPollSeconds { get; set; } = 30;

        /// <summary>Seconds after startup before health failures can alert.</summary>
        public int StartupGraceSeconds { get; set; } = 60;

        /// <summary>Consecutive unhealthy checks required before a health alert.</summary>
        public int HealthFailureThreshold { get; set; } = 3;

        /// <summary>HTTP 5xx responses inside the spike window required before an alert.</summary>
        public int ErrorSpikeThreshold { get; set; } = 10;

        /// <summary>Minutes counted by the error-spike check.</summary>
        public int ErrorSpikeWindowMinutes { get; set; } = 5;

        /// <summary>Minutes before the same alert can be sent again.</summary>
        public int AlertCooldownMinutes { get; set; } = 15;
    }
}
