using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.HubResidents.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class DataSubjectRightsRequestDto
    {
        public Guid Id { get; init; }
        public Guid ResidentId { get; init; }
        public Guid SocietyId { get; init; }
        public string RequestType { get; init; } = string.Empty;
        public string Status { get; init; } = string.Empty;
        public string? Detail { get; init; }
        public string? RequestPayloadJson { get; init; }
        public DateTime RequestedAtUtc { get; init; }
        public DateTime ReceivedAtUtc { get; init; }
        public DateTime? AcknowledgeDueAtUtc { get; init; }
        public DateTime? AcknowledgedAtUtc { get; init; }
        public DateTime? StartedAtUtc { get; init; }
        public DateTime? CompletedAtUtc { get; init; }
        public DateTime SlaDueAtUtc { get; init; }
        public DateTime DueByUtc { get; init; }
        public bool SlaPaused { get; init; }
        public int SlaRemainingMinutes { get; init; }
        public int SlaPausedTotalMinutes { get; init; }
        public DateTime? SlaPausedAtUtc { get; init; }
        public DateTime? SlaResumedAtUtc { get; init; }
        public Guid? DecidedByUserId { get; init; }
        public DateTime? DecidedAtUtc { get; init; }
        public string? DecisionNote { get; init; }
        public string? Outcome { get; init; }
        public string? AdminNotes { get; init; }
        public Guid? LinkedErasureRequestId { get; init; }
        public string? ResidentName { get; init; }
        public string? ResidentPhone { get; init; }
        public string? SocietyName { get; init; }
        public bool AcknowledgementOverdue { get; init; }
        public bool FulfilmentOverdue { get; init; }
        public bool Overdue { get; init; }
        public string AcknowledgeTarget { get; init; } = "2 business days";
        public string FulfilTarget { get; init; } = "30 calendar days";
        public string? AccessExportJson { get; init; }
        public DateTime? AccessExportGeneratedAtUtc { get; init; }
    }
}
