using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class DataSubjectErasureRequestDto
    {
        public Guid Id { get; init; }
        public Guid ResidentId { get; init; }
        public Guid SocietyId { get; init; }
        public string Status { get; init; } = string.Empty;
        public string Origin { get; init; } = string.Empty;
        public bool RequiresSocietyApproval { get; init; }
        public string ApprovalReasonCode { get; init; } = string.Empty;
        public string ApprovalReasonSummary { get; init; } = string.Empty;
        public bool SlaPaused { get; init; }
        public DateTime RequestedAtUtc { get; init; }
        public DateTime? SlaPausedAtUtc { get; init; }
        public DateTime? SlaResumedAtUtc { get; init; }
        public DateTime? DecidedAtUtc { get; init; }
        public string? DecisionNote { get; init; }
        public DateTime? CompletedAtUtc { get; init; }
        public string? ResidentDisplayName { get; init; }
        public string? ResidentUnit { get; init; }
    }
}
