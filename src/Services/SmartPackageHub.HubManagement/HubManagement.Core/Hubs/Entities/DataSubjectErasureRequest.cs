using SmartPackageHub.Domains.Abstractions.Entities;
using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Core.Hubs.Entities
{
    /// <summary>
    /// Resident (or system retention) request to erase personal data — US-SPH-04.
    /// Society approval is required while the resident is an active member of a live society.
    /// </summary>
    [ExcludeFromCodeCoverage]
    public sealed class DataSubjectErasureRequest : EntityBase, IAggregateRoot
    {
        public const string StatusSubmitted = "Submitted";
        public const string StatusAwaitingSocietyApproval = "AwaitingSocietyApproval";
        public const string StatusApproved = "Approved";
        public const string StatusRejected = "Rejected";
        public const string StatusCompleted = "Completed";
        public const string StatusCancelled = "Cancelled";

        public const string OriginResident = "Resident";
        public const string OriginRetentionPurge = "RetentionPurge";

        public const string ReasonActiveLiveSociety = "ActiveMemberLiveSociety";
        public const string ReasonResidentInactive = "ResidentInactiveOrRemoved";
        public const string ReasonSocietyOffboarded = "SocietyOffboarded";
        public const string ReasonRetentionPurge = "RetentionPurgeAutomated";

        public Guid ResidentId { get; private set; }
        public Guid SocietyId { get; private set; }
        public string Status { get; private set; } = StatusSubmitted;
        public string Origin { get; private set; } = OriginResident;
        public bool RequiresSocietyApproval { get; private set; }
        public string ApprovalReasonCode { get; private set; } = string.Empty;
        public DateTime RequestedAtUtc { get; private set; }
        public DateTime? ConfirmedAtUtc { get; private set; }
        public DateTime? SlaPausedAtUtc { get; private set; }
        public DateTime? SlaResumedAtUtc { get; private set; }
        public Guid? DecidedByUserId { get; private set; }
        public DateTime? DecidedAtUtc { get; private set; }
        public string? DecisionNote { get; private set; }
        public DateTime? CompletedAtUtc { get; private set; }

        private DataSubjectErasureRequest()
        {
        }

        private DataSubjectErasureRequest(
            Guid residentId,
            Guid societyId,
            string origin,
            bool requiresSocietyApproval,
            string approvalReasonCode,
            DateTime requestedAtUtc)
        {
            ResidentId = residentId;
            SocietyId = societyId;
            Origin = origin;
            RequiresSocietyApproval = requiresSocietyApproval;
            ApprovalReasonCode = approvalReasonCode;
            RequestedAtUtc = requestedAtUtc;
            ConfirmedAtUtc = requestedAtUtc;
            Status = requiresSocietyApproval ? StatusAwaitingSocietyApproval : StatusSubmitted;
            if (requiresSocietyApproval)
                SlaPausedAtUtc = requestedAtUtc;
        }

        public static DataSubjectErasureRequest Create(
            Guid residentId,
            Guid societyId,
            string origin,
            bool requiresSocietyApproval,
            string approvalReasonCode,
            DateTime? requestedAtUtc = null)
        {
            if (residentId == Guid.Empty)
                throw new ArgumentException("Resident is required.", nameof(residentId));
            if (societyId == Guid.Empty)
                throw new ArgumentException("Society is required.", nameof(societyId));
            if (string.IsNullOrWhiteSpace(origin))
                throw new ArgumentException("Origin is required.", nameof(origin));
            if (string.IsNullOrWhiteSpace(approvalReasonCode))
                throw new ArgumentException("Approval reason is required.", nameof(approvalReasonCode));

            var at = requestedAtUtc ?? DateTime.UtcNow;
            if (at.Kind != DateTimeKind.Utc)
                at = DateTime.SpecifyKind(at.ToUniversalTime(), DateTimeKind.Utc);

            return new DataSubjectErasureRequest(
                residentId,
                societyId,
                origin.Trim(),
                requiresSocietyApproval,
                approvalReasonCode.Trim(),
                at);
        }

        public bool IsSlaPaused =>
            string.Equals(Status, StatusAwaitingSocietyApproval, StringComparison.Ordinal)
            && SlaPausedAtUtc.HasValue
            && !SlaResumedAtUtc.HasValue;

        public void Approve(Guid decidedByUserId, string? note, DateTime? atUtc = null)
        {
            EnsureAwaiting();
            if (decidedByUserId == Guid.Empty)
                throw new ArgumentException("Decision actor is required.", nameof(decidedByUserId));

            var at = NormalizeUtc(atUtc);
            Status = StatusApproved;
            DecidedByUserId = decidedByUserId;
            DecidedAtUtc = at;
            DecisionNote = TrimNote(note);
            SlaResumedAtUtc = at;
        }

        public void Reject(Guid decidedByUserId, string? note, DateTime? atUtc = null)
        {
            EnsureAwaiting();
            if (decidedByUserId == Guid.Empty)
                throw new ArgumentException("Decision actor is required.", nameof(decidedByUserId));

            var at = NormalizeUtc(atUtc);
            Status = StatusRejected;
            DecidedByUserId = decidedByUserId;
            DecidedAtUtc = at;
            DecisionNote = TrimNote(note);
            SlaResumedAtUtc = at;
        }

        public void MarkCompleted(DateTime? atUtc = null)
        {
            if (Status is StatusRejected or StatusCancelled or StatusCompleted)
                throw new InvalidOperationException($"Cannot complete erase request in status {Status}.");

            var at = NormalizeUtc(atUtc);
            Status = StatusCompleted;
            CompletedAtUtc = at;
            if (SlaPausedAtUtc.HasValue && !SlaResumedAtUtc.HasValue)
                SlaResumedAtUtc = at;
        }

        private void EnsureAwaiting()
        {
            if (!string.Equals(Status, StatusAwaitingSocietyApproval, StringComparison.Ordinal))
                throw new InvalidOperationException("Erase request is not awaiting society approval.");
        }

        private static DateTime NormalizeUtc(DateTime? atUtc)
        {
            var at = atUtc ?? DateTime.UtcNow;
            return at.Kind == DateTimeKind.Utc
                ? at
                : DateTime.SpecifyKind(at.ToUniversalTime(), DateTimeKind.Utc);
        }

        private static string? TrimNote(string? note) =>
            string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }
}
