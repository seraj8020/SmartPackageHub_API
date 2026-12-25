using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Support.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class AdminSupportQueueItemDto
    {
        public Guid Id { get; set; }
        public string Kind { get; set; } = "Support";
        public Guid SocietyId { get; set; }
        public string SocietyName { get; set; } = string.Empty;
        public Guid ResidentId { get; set; }
        public string? ResidentName { get; set; }
        public string Reference { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string Priority { get; set; } = string.Empty;
        public string SlaKind { get; set; } = "Support";
        public DateTime RequestedAtUtc { get; set; }
        public DateTime? FirstResponseDueAtUtc { get; set; }
        public DateTime? ResolutionDueAtUtc { get; set; }
        public string FirstResponseSla { get; set; } = "OnTrack";
        public string ResolutionSla { get; set; } = "OnTrack";
        public string SlaStatus { get; set; } = "OnTrack";
        public bool CanRecordFirstResponse { get; set; }
        public bool CanResolve { get; set; }
    }
}
