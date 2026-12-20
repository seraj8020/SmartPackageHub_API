using System.Diagnostics.CodeAnalysis;

namespace HubManagement.Application.Analytics.DTOs
{
    [ExcludeFromCodeCoverage]
    public sealed class SensitiveAuditEventDto
    {
        public Guid Id { get; set; }
        public Guid SocietyId { get; set; }
        public string? SocietyName { get; set; }
        public Guid ActorUserId { get; set; }
        public string? ActorName { get; set; }
        public string Action { get; set; } = string.Empty;
        public string EntityName { get; set; } = string.Empty;
        public Guid EntityId { get; set; }
        public DateTime ExecutedAtUtc { get; set; }
        public string? Details { get; set; }
    }
}
