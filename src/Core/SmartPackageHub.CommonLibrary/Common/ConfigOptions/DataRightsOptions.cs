namespace SmartPackageHub.Common.ConfigOptions
{
    /// <summary>SLA and defaults for resident data-rights requests (US-SPH-10).</summary>
    public sealed class DataRightsOptions
    {
        public const string SectionName = "DataRights";

        /// <summary>Calendar days from request to SLA due (paused while awaiting society erase approval).</summary>
        public int SlaDays { get; set; } = 30;
    }
}
