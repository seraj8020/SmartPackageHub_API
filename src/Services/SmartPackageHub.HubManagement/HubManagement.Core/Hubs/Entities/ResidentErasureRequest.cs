using SmartPackageHub.Domains.Abstractions.Entities;

namespace HubManagement.Core.Hubs.Entities;

public sealed class ResidentErasureRequest : EntityBase, IAggregateRoot
{
    public Guid ResidentId { get; private set; }
    public Guid SocietyId { get; private set; }
    public Guid? SupportRequestId { get; private set; }
    public string Status { get; private set; } = "";
    public bool SocietyApprovalRequired { get; private set; }
    public string? ExemptionReason { get; private set; }
    public DateTime RequestedAtUtc { get; private set; }
    public DateTime? ApprovalRequestedAtUtc { get; private set; }
    public DateTime? ApprovalDecidedAtUtc { get; private set; }
    public Guid? DecidedByUserId { get; private set; }
    public string? DecisionReason { get; private set; }
    public DateTime? SlaPausedAtUtc { get; private set; }
    public DateTime? SlaResumedAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public DateTime? RetentionStartedAtUtc { get; private set; }
    public DateTime? RetentionEndsAtUtc { get; private set; }

    private ResidentErasureRequest() { }

    public static ResidentErasureRequest Create(Guid residentId, Guid societyId, bool approvalRequired, string? exemptionReason)
    {
        if (residentId == Guid.Empty || societyId == Guid.Empty) throw new ArgumentException("Resident and society are required.", nameof(residentId));
        var now = DateTime.UtcNow;
        return new ResidentErasureRequest
        {
            Id = Guid.NewGuid(), ResidentId = residentId, SocietyId = societyId,
            Status = approvalRequired ? "Awaiting society approval" : "Processing",
            SocietyApprovalRequired = approvalRequired,
            ExemptionReason = string.IsNullOrWhiteSpace(exemptionReason) ? null : exemptionReason.Trim(),
            RequestedAtUtc = now,
            ApprovalRequestedAtUtc = approvalRequired ? now : null,
            SlaPausedAtUtc = approvalRequired ? now : null,
        };
    }

    public void Decide(Guid actorId, bool approve, string? reason)
    {
        if (!string.Equals(Status, "Awaiting society approval", StringComparison.Ordinal)) throw new InvalidOperationException("This request is not awaiting society approval.");
        if (actorId == Guid.Empty) throw new ArgumentException("Decision actor is required.", nameof(actorId));
        if (!approve && string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("A rejection reason is required.", nameof(reason));
        ApprovalDecidedAtUtc = DateTime.UtcNow;
        DecidedByUserId = actorId;
        DecisionReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        SlaResumedAtUtc = ApprovalDecidedAtUtc;
        Status = approve ? "Processing" : "Rejected";
    }

    public void LinkSupportRequest(Guid supportRequestId)
    {
        if (supportRequestId == Guid.Empty) throw new ArgumentException("Support request is required.", nameof(supportRequestId));
        SupportRequestId = supportRequestId;
    }

    public void Complete()
    {
        if (!string.Equals(Status, "Purging", StringComparison.Ordinal)) throw new InvalidOperationException("Only claimed retention requests can be completed.");
        Status = "Completed";
        CompletedAtUtc = DateTime.UtcNow;
    }

    public bool ClaimPurge()
    {
        if (!string.Equals(Status, "Retention", StringComparison.Ordinal) || RetentionEndsAtUtc > DateTime.UtcNow) return false;
        Status = "Purging";
        return true;
    }

    public void ReleasePurgeClaim()
    {
        if (string.Equals(Status, "Purging", StringComparison.Ordinal)) Status = "Retention";
    }

    public void StartRetention(DateTime? nowUtc = null)
    {
        if (!string.Equals(Status, "Processing", StringComparison.Ordinal)) throw new InvalidOperationException("Only processing requests can enter retention.");
        var started = nowUtc ?? DateTime.UtcNow;
        RetentionStartedAtUtc = started;
        RetentionEndsAtUtc = started.AddDays(60);
        Status = "Retention";
    }

    public void StartRetentionAfterOffboarding(DateTime? nowUtc = null)
    {
        if (string.Equals(Status, "Awaiting society approval", StringComparison.Ordinal))
        {
            ApprovalDecidedAtUtc = nowUtc ?? DateTime.UtcNow;
            DecisionReason = "Society offboarded; retention started without society approval.";
            SlaResumedAtUtc = ApprovalDecidedAtUtc;
            SocietyApprovalRequired = false;
            ExemptionReason = "Society offboarded";
            Status = "Processing";
        }
        StartRetention(nowUtc);
    }
}
