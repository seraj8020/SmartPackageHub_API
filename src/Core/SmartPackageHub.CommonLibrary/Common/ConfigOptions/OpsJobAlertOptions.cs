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
    }
}
