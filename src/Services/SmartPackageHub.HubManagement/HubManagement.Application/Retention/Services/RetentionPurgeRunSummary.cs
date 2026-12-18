using SmartPackageHub.Common.ConfigOptions;

namespace HubManagement.Application.Retention.Services
{
    public sealed class RetentionPurgeRunSummary
    {
        public DateTime StartedAtUtc { get; set; }
        public DateTime? FinishedAtUtc { get; set; }
        public int SocietiesScanned { get; set; }
        public int CandidatesFound { get; set; }
        public int AnonymisedCount { get; set; }
        public int HardDeletedCount { get; set; }
        public int SkippedCount { get; set; }
        public int ErrorCount { get; set; }
        public int DefaultRetentionMonths { get; set; }
        public string DefaultPostRetentionAction { get; set; } = RetentionPurgeOptions.ActionAnonymise;
    }
}
