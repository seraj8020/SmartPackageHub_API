namespace HubManagement.Application.Analytics.Services
{
    public static class SensitiveAuditActions
    {
        public const string PhotoCaptured = "PhotoCaptured";
        public const string PhotoViewed = "PhotoViewed";
        public const string PhotoSignedUrlIssued = "PhotoSignedUrlIssued";
        public const string PickupOtpGenerated = "PickupOtpGenerated";
        public const string PickupOtpRegenerated = "PickupOtpRegenerated";
        public const string PodCaptured = "PodCaptured";
        public const string PackageDelivered = "PackageDelivered";
        public const string CollectorAdded = "CollectorAdded";
        public const string CollectorRevoked = "CollectorRevoked";
        public const string ConsentAccepted = "ConsentAccepted";
        public const string ConsentWithdrawn = "ConsentWithdrawn";
        public const string RightsRequestCreated = "RightsRequestCreated";
        public const string RightsRequestAcknowledged = "RightsRequestAcknowledged";
        public const string RightsRequestCompleted = "RightsRequestCompleted";
        public const string RightsRequestRejected = "RightsRequestRejected";
        public const string ResidentAccessExportDownloaded = "ResidentAccessExportDownloaded";
        public const string SocietyOffboardExport = "SocietyOffboardExport";
        public const string AuditTrailExport = "AuditTrailExport";

        public static readonly IReadOnlyList<string> All =
        [
            PhotoCaptured,
            PhotoViewed,
            PhotoSignedUrlIssued,
            PickupOtpGenerated,
            PickupOtpRegenerated,
            PodCaptured,
            PackageDelivered,
            CollectorAdded,
            CollectorRevoked,
            ConsentAccepted,
            ConsentWithdrawn,
            RightsRequestCreated,
            RightsRequestAcknowledged,
            RightsRequestCompleted,
            RightsRequestRejected,
            ResidentAccessExportDownloaded,
            SocietyOffboardExport,
            AuditTrailExport,
        ];

        public static bool IsSensitive(string? action) =>
            !string.IsNullOrWhiteSpace(action)
            && All.Any(item => string.Equals(item, action, StringComparison.OrdinalIgnoreCase));
    }
}
