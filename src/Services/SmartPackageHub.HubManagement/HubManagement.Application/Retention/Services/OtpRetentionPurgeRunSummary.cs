namespace HubManagement.Application.Retention.Services
{
    public sealed class OtpRetentionPurgeRunSummary
    {
        public DateTime StartedAtUtc { get; set; }
        public DateTime? FinishedAtUtc { get; set; }
        public int PostDeliveryGraceDays { get; set; }
        public int CandidatesFound { get; set; }
        public int PostDeliveryCandidates { get; set; }
        public int ExpiredUnusedCandidates { get; set; }
        public int DeletedCount { get; set; }
        public int ErrorCount { get; set; }
    }
}
