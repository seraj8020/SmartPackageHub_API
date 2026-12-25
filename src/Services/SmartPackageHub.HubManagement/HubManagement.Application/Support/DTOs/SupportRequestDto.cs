using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Support.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class SupportRequestDto
    {
        public Guid Id { get; set; }
        public Guid SocietyId { get; set; }
        public Guid ResidentId { get; set; }
        public string ReferenceCode { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Urgency { get; set; } = "Normal";
        public string Message { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string SupportEmail { get; set; } = string.Empty;
        public DateTime RequestedAtUtc { get; set; }
        public string Priority { get; set; } = "P2";
        public string SlaKind { get; set; } = "Support";
        public DateTime? FirstResponseDueAtUtc { get; set; }
        public DateTime? ResolutionDueAtUtc { get; set; }
        public DateTime? FirstRespondedAtUtc { get; set; }
        public DateTime? ResolvedAtUtc { get; set; }
        public Guid? LinkedRightsRequestId { get; set; }
        public string FirstResponseSla { get; set; } = "OnTrack";
        public string ResolutionSla { get; set; } = "OnTrack";
        public string SlaStatus { get; set; } = "OnTrack";
        public string? FirstResponseTarget { get; set; }
        public string? ResolutionTarget { get; set; }
    }
}
