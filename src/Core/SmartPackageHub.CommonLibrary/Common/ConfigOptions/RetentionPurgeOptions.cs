using System.Diagnostics.CodeAnalysis;

namespace SmartPackageHub.Common.ConfigOptions
{
    /// <summary>
    /// Automated delivered-package retention purge (ENG-DPDP-03). Disabled until enabled per environment.
    /// </summary>
    [ExcludeFromCodeCoverage]
    public sealed class RetentionPurgeOptions
    {
        public const string SectionName = "RetentionPurge";

        public const string ActionAnonymise = "Anonymise";
        public const string ActionHardDelete = "HardDelete";

        /// <summary>When false, the worker idles and does not purge packages.</summary>
        public bool Enabled { get; set; }

        /// <summary>How often the worker wakes (minutes).</summary>
        public int PollMinutes { get; set; } = 60;

        /// <summary>Platform default when a society has no override (clamped 12–24).</summary>
        public int DefaultRetentionMonths { get; set; } = 24;

        /// <summary><see cref="ActionAnonymise"/> or <see cref="ActionHardDelete"/>.</summary>
        public string DefaultPostRetentionAction { get; set; } = ActionAnonymise;

        /// <summary>Max packages processed per wake across all societies.</summary>
        public int BatchSize { get; set; } = 100;

        /// <summary>
        /// Optional UserId for AuditLog FK. When empty, the job uses the first PlatformAdmin user.
        /// </summary>
        public Guid? AuditActorUserId { get; set; }
    }
}
