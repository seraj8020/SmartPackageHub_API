namespace SmartPackageHub.Common.ConfigOptions
{
    /// <summary>
    /// Automated retention purge (no society approval). Disabled until Legal locks ENG-DPDP-03 clocks.
    /// </summary>
    public sealed class RetentionPurgeOptions
    {
        public const string SectionName = "RetentionPurge";

        /// <summary>When false, the worker idles and does not create erase requests.</summary>
        public bool Enabled { get; set; }

        /// <summary>How often the worker wakes (minutes).</summary>
        public int PollMinutes { get; set; } = 60;
    }
}
